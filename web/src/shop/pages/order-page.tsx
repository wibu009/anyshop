import { formatQuantity } from '../../shared/lib/units'
import { useEffect, useMemo, useState } from 'react'
import { renderSVG } from 'uqr'
import { NotFound } from './not-found'
import { knownOrders, rememberOrder, startPayment } from '../orders'
import { Follow } from '../components/follow'
import { WriteReviews } from '../components/reviews'
import { Link } from '../router'
import type { Stage, TrackedOrder } from '../types'
import { useTitle } from '../use-title'
import { api, ApiError } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { formatMoney, formatTime, formatDate } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

const messages: Record<Stage, [title: string, text: string]> = {
  WaitingForPayment: [t('Please pay to complete your order'), t('We hold the goods for you until the money arrives.')],
  Preparing: [t('Thank you! We have your order'), t('We are getting it ready.')],
  Ready: [t('Your order is ready'), t('You can pick it up now.')],
  OnTheWay: [t('Your order is on the way'), ''],
  DeliveryFailed: [t('The delivery did not work'), t('The carrier could not hand over the goods. Please contact the shop.')],
  Done: [t('Everything is done'), t('Enjoy it!')],
  Cancelled: [t('This order is cancelled'), ''],
}

function steps(order: TrackedOrder) {
  const all = [
    ...(order.payment !== 'OnReceipt' || order.deposit !== '0' ? [['WaitingForPayment', t('Pay')]] : []),
    ['Preparing', t('Get ready')],
    order.delivery === 'Delivery' ? ['OnTheWay', t('Deliver')] : ['Ready', t('Pick up')],
    ['Done', t('Done')],
  ]
  const now = all.findIndex(([stage]) => stage === (order.stage === 'DeliveryFailed' ? 'OnTheWay' : order.stage))
  return all.map(([stage, name], i) => ({ stage, name, state: i < now || order.stage === 'Done' ? 'past' : i === now ? 'now' : 'later' }))
}

function Transfer({ order }: { order: TrackedOrder }) {
  const { transfer } = order
  const code = useMemo(() => transfer?.qrText && renderSVG(transfer.qrText, { border: 2 }), [transfer?.qrText])
  if (!transfer) return null
  const rows = [
    [t('Bank'), transfer.bankName],
    [t('Account'), transfer.accountNumber],
    [t('Name'), transfer.holder],
    [t('Amount'), formatMoney(transfer.amount, order.currency)],
    [t('Message'), transfer.message],
  ]
  return (
    <section className="panel transfer">
      <h2>{t('Send the money here')}</h2>
      {code && <img src={`data:image/svg+xml,${encodeURIComponent(code)}`} alt={t('Code for your banking app')} width="220" height="220" />}
      <dl>
        {rows.map(([name, value]) => (
          <div key={name}>
            <dt>{name}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <p className="muted">{t('Write the message exactly like this, so we find your payment. {payBefore}', { payBefore: order.payBefore && t('Please pay before {payBefore}.', { payBefore: formatTime(order.payBefore) }) })}</p>
    </section>
  )
}

function PayOnline({ order, token, onChecked }: { order: TrackedOrder; token: string; onChecked: () => void }) {
  const { busy, error, run } = useAction()
  const { online } = order
  if (!online) return null
  return (
    <section className="panel transfer">
      <h2>{t('Pay {amountDue}', { amountDue: formatMoney(order.dueNow, order.currency) })}</h2>
      {online.problem !== null && <p className="notice">{t('The last try to pay did not work. {problem}', { problem: online.problem })}</p>}
      {online.isBeingChecked && (
        <p>
          {t('Did you pay already? It can take a few minutes until we hear about it.')}{' '}
          <button type="button" className="plain" disabled={busy} onClick={() => void run(async () => (await api.post('/web-shop/orders/check-payment', { token }), onChecked()))}>
            {t('Ask again now')}
          </button>
        </p>
      )}
      {online.gateway ? (
        <button type="button" className="button" disabled={busy} onClick={() => void run(async () => window.location.assign(await startPayment(token)))}>
          {online.problem !== null || online.isBeingChecked ? t('Try to pay again') : t('Pay with {gateway}', { gateway: online.gateway })}
        </button>
      ) : (
        <p className="notice">{t('The shop cannot take payments here at the moment. Please contact it.')}</p>
      )}
      <ErrorBox error={error} />
      {order.payBefore && <p className="muted">{t('Please pay before {payBefore}.', { payBefore: formatTime(order.payBefore) })}</p>}
    </section>
  )
}

/** A day of the shop, such as 2026-12-31. */
const isOver = (day: string) => day < new Date().toLocaleDateString('sv')

export function OrderPage({ token }: { token: string }) {
  const [order, setOrder] = useState<TrackedOrder>()
  const [error, setError] = useState<unknown>()
  const cancelling = useAction()
  const [turn, setTurn] = useState(0)
  useTitle(order ? t('Order {number}', { number: order.number }) : t('Order'))
  useEffect(() => {
    let current = true
    const load = () =>
      api.post<TrackedOrder>('/web-shop/orders/track', { token }).then(
        (found) => {
          if (!current) return
          rememberOrder(token, found)
          setOrder(found)
          setError(undefined)
        },
        (e: unknown) => current && setError(e),
      )
    void load()
    // The page often stays open while the customer pays or waits.
    const timer = setInterval(() => document.visibilityState === 'visible' && void load(), 30_000)
    return () => {
      current = false
      clearInterval(timer)
    }
  }, [token, turn])

  if (!order) {
    if (error instanceof ApiError && error.status === 404) return <NotFound what={t('order')} />
    return error ? <div className="inner simple"><ErrorBox error={error} /></div> : <div className="loading" aria-busy="true" />
  }
  const money = (value: string) => formatMoney(value, order.currency)
  const [title, text] = messages[order.stage]
  return (
    <div className="inner order-page">
      <p className="eyebrow">{t('Order {number}', { number: order.number })}</p>
      <h1>{title}</h1>
      <p className="lead">{order.stage === 'Cancelled' ? order.cancelReason : order.stage === 'WaitingForPayment' && order.waitsFor ? t('We keep your place in the line until the money arrives.') : text}</p>
      {order.waitsFor && ['WaitingForPayment', 'Preparing'].includes(order.stage) && <p className="notice">{isOver(order.waitsFor) ? t('Some of the goods are not in the shop yet. They take longer than planned.') : t('Some of the goods are not in the shop yet. They should come on {day}.', { day: formatDate(order.waitsFor) })}</p>}
      {order.stage === 'WaitingForPayment' && order.payment === 'OnReceipt' && <p>{t('Please bring the deposit of {deposit} to the shop.', { deposit: formatMoney(order.dueNow, order.currency) })}</p>}
      {order.stage !== 'Cancelled' && (
        <ol className="steps">
          {steps(order).map((step) => (
            <li key={step.stage} data-state={step.state} aria-current={step.state === 'now' ? 'step' : undefined}>
              {step.name}
            </li>
          ))}
        </ol>
      )}
      <div className="two-columns">
        <div>
          <Transfer order={order} />
          <PayOnline order={order} token={token} onChecked={() => setTurn((n) => n + 1)} />
          <Follow order={order} token={token} />
          {order.shipment && order.shipment.carrier !== 'Own delivery' && (
            <p>
              {t('Sent with {carrier}{trackingCode}, {sentAt}.', { carrier: order.shipment.carrier, trackingCode: order.shipment.trackingCode && <>{t(', number {trackingCode}', { trackingCode: order.shipment.trackingCode })}</>, sentAt: formatTime(order.shipment.sentAt) })}
            </p>
          )}
          <ul className="cart-lines">
            {order.lines.map((line, i) => (
              <li className="order-line" key={i}>
                <span>
                  {formatQuantity(line.quantity, line.unit)} × {line.productName}
                  {(line.options || line.serial) && <small className="muted"> {[line.options, line.serial].filter(Boolean).join(', ')}</small>}
                  {line.note && <small className="muted"> “{line.note}”</small>}
                </span>
                <strong>{money(line.lineTotal)}</strong>
              </li>
            ))}
          </ul>
          <WriteReviews order={order} token={token} onSaved={() => setTurn((n) => n + 1)} />
          {order.returnableUntil && <p className="muted">{t('You can bring the goods back until {returnableUntil}.', { returnableUntil: formatTime(order.returnableUntil) })}</p>}
        </div>
        <aside className="panel">
          <dl className="totals">
            <div>
              <dt>{t('Products')}</dt>
              <dd>{money(order.goodsTotal)}</dd>
            </div>
            {order.delivery === 'Delivery' && (
              <div>
                <dt>{t('Delivery')}</dt>
                <dd>{order.deliveryFee === '0' ? t('Free') : money(order.deliveryFee)}</dd>
              </div>
            )}
            <div className="sum">
              <dt>{t('Total')}</dt>
              <dd>{money(order.total)}</dd>
            </div>
            {order.amountPaid !== '0' && (
              <div>
                <dt>{t('Paid')}</dt>
                <dd>{money(order.amountPaid)}</dd>
              </div>
            )}
            {order.amountRefunded !== '0' && (
              <div>
                <dt>{t('Paid back')}</dt>
                <dd>{money(order.amountRefunded)}</dd>
              </div>
            )}
            {order.dueNow !== '0' && order.dueNow !== order.amountDue && (
              <div>
                <dt>{t('To pay now')}</dt>
                <dd>{money(order.dueNow)}</dd>
              </div>
            )}
            {order.amountDue !== '0' && (
              <div>
                <dt>{order.deposit !== '0' ? t('To pay in all') : t('Still to pay')}</dt>
                <dd>{money(order.amountDue)}</dd>
              </div>
            )}
          </dl>
          <p className="muted">
            {t('For {contactName}, {contactPhone}. Keep the address of this page: it always shows how far your order is.', { contactName: order.contactName, contactPhone: order.contactPhone })}
          </p>
          {order.isClaimable && (
            <button
              type="button"
              className="plain"
              disabled={cancelling.busy}
              onClick={() =>
                void cancelling.run(async () => {
                  await api.post<void>('/web-shop/account/claim', { token })
                  setTurn((n) => n + 1)
                })
              }
            >
              {t('Put it into my account')}
            </button>
          )}
          {order.canCancel && (
            <button
              type="button"
              className="plain"
              disabled={cancelling.busy}
              onClick={() =>
                confirm(t('Cancel this order?')) &&
                void cancelling.run(async () => {
                  await api.post<void>('/web-shop/orders/cancel', { token })
                  setTurn((n) => n + 1)
                })
              }
            >
              {t('Cancel the order')}
            </button>
          )}
          <ErrorBox error={cancelling.error} />
        </aside>
      </div>
    </div>
  )
}

export function KnownOrders() {
  const orders = knownOrders()
  if (orders.length === 0) return null
  return (
    <>
      <h2>{t('Ordered with this device')}</h2>
      <ul className="short-list">
        {orders.map((order) => (
          <li key={order.token}>
            <Link href={`/order#${order.token}`}>{order.number}</Link> <span className="muted">{formatTime(order.placedAt)}</span>
          </li>
        ))}
      </ul>
    </>
  )
}
