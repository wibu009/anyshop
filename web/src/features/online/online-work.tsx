import { isAmount } from '../../shared/lib/amount'
import { sourceNames } from './sources'
import { useCallback, useEffect, useRef, useState } from 'react'
import { BookForm, BookingCard, type Parcel } from './carrier-booking'
import type { CustomerMessage, GatewayPayment, OnlineOrder, Shipment } from './types'
import { useSensitiveAction } from '../account/use-sensitive-action'
import { can, useUser } from '../account/user-context'
import { useCatalog } from '../catalog/use-catalog'
import { keepEnter } from '../orders/scanner'
import type { Order } from '../orders/types'
import { BankRefunds, RemoveDetails } from '../payments/bank-refunds'
import { CounterPayment, takeText, useCounterPayment } from '../payments/counter-payment'
import { ShiftSelect, useShift } from '../payments/shift-select'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useSafeSubmit } from '../../shared/hooks/use-safe-submit'
import { say } from '../../shared/i18n/say'
import { currencyDecimals, formatMoney, formatTime, formatDate } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { UnansweredNotice } from '../../shared/ui/unanswered-notice'
import { t } from '../../shared/i18n/t'
import { useLoad } from '../../shared/hooks/use-load'
import { describeDays, type DeliveryMap } from '../../shared/lib/journey'
import { DeliveryMapView } from '../../shared/ui/delivery-map'
import { Journey } from '../../shared/ui/journey'

/** In which state the goods of a failed delivery are. */
function Conditions({ order, conditions, onChange }: { order: Order; conditions: Record<string, string>; onChange: (lineId: string, condition: string) => void }) {
  const catalog = useCatalog()
  return order.lines.map((line) => {
    const name = [line.productName, line.options, line.serial].filter(Boolean).join(', ')
    const isMade = catalog.find(line.variantId)?.hasStock === false && line.parts.length === 0
    return (
      <Field key={line.id} label={name}>
        <select value={conditions[line.id] ?? 'Resellable'} onChange={(e) => onChange(line.id, e.target.value)}>
          <option value="Resellable">{isMade ? t('Came back, but nobody sells it a second time') : t('Can be sold again')}</option>
          {!isMade && <option value="Damaged">{t('Damaged, does not go back into stock')}</option>}
          <option value="Lost">{t('The carrier lost it')}</option>
        </select>
      </Field>
    )
  })
}

interface Props {
  order: Order
  online: OnlineOrder
  onChanged: (order: Order) => void
}

const shipmentStates = { OnTheWay: t('On the way'), Delivered: t('Delivered'), Failed: t('Delivery failed, on the way back'), CameBack: t('Back in the shop') }

const requestNames = { transfer: t('transfer'), shipment: t('shipment'), return: t('return'), 'online refund': t('online refund') }

/** Keeps a request with money or goods until the server gives a clear answer, also over a reload. */
function useOrderRequest<TBody extends object>(name: keyof typeof requestNames, path: string, { order, onChanged }: Props) {
  const request = useSafeSubmit<TBody, Order>(`${name} of order ${order.id}`, path)
  return {
    ...request,
    send: (body: TBody) => void request.submit(body, onChanged),
    notice: request.unanswered && <UnansweredNotice what={requestNames[name]} onRetry={() => void request.retry(onChanged)} onDiscard={request.discard} />,
  }
}

function TransferForm(props: Props) {
  const { order, online } = props
  const [amount, setAmount] = useState(online.due === '0' ? '' : online.dueNow !== '0' ? online.dueNow : online.due)
  const [reference, setReference] = useState('')
  const { busy, error, unanswered, notice, send } = useOrderRequest('transfer', '/bank-transfers', props)
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        send({ orderId: order.id, amount, ...(reference.trim() && { reference }) })
      }}
    >
      <h3>{t('Money arrived on the bank account')}</h3>
      {notice}
      <p className="muted">{t('Only what you see on the account, even if it is too much or too little.')}</p>
      {online.isBooked && online.bookings.some((b) => b.toCollect !== '0' && ['Waiting', 'Booked', 'Cancelling'].includes(b.status)) && (
        <p className="warning">{t('The carrier was told to collect money for this order, and it will. If the customer has paid already, cancel the pick-up and ask the carrier again.')}</p>
      )}
      <Field label={t('Amount')} error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label={t('Reference of the bank (optional)')} error={fieldError(error, 'reference')}>
        <input value={reference} onChange={(e) => setReference(e.target.value)} maxLength={200} />
      </Field>
      <button disabled={busy || unanswered}>{t('Record the transfer')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** Who of the shop can bring an order. Nothing if nobody can. */
function CourierSelect({ locationId, label, nobody, value, onChange, error }: { locationId: string; label: string; nobody: string; value: string; onChange: (id: string) => void; error?: string }) {
  const couriers = useLoad<{ id: string; name: string }[]>(`/couriers?locationId=${locationId}`).data
  if (!couriers || couriers.length === 0) return null
  return (
    <Field label={label} error={error}>
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">{nobody}</option>
        {couriers.map((c) => (
          <option key={c.id} value={c.id}>
            {c.name}
          </option>
        ))}
      </select>
    </Field>
  )
}

const noParcel: Parcel = { carriers: [], street: null, ward: null, province: null, weight: 0, isWeightGuessed: false, length: 0, width: 0, height: 0 }

function SendForm(props: Props) {
  const { order, online } = props
  const [carrier, setCarrier] = useState(localStorage.getItem('anyshop.carrier') ?? '')
  const [trackingCode, setTrackingCode] = useState('')
  const [courierId, setCourierId] = useState('')
  const [arriveUntil, setArriveUntil] = useState('')
  const { busy, error, unanswered, notice, send } = useOrderRequest('shipment', '/shipments', props)
  // Carriers that AnyShop can ask by itself come first, and the one whose fee the customer paid is the first of them.
  const { data, error: loadError, reload } = useLoad<Parcel>(`/online-orders/${order.id}/parcel`)
  // Without this answer, people can still send it by hand.
  const parcel = data ?? (loadError ? { ...noParcel } : undefined)
  const [chosen, setChosen] = useState<string>()
  const carrierId = chosen ?? parcel?.carriers[0]?.id ?? ''
  if (!parcel) return null
  const choice = parcel.carriers.length > 0 && (
    <Field label={t('Who brings it')}>
      <select value={carrierId} onChange={(e) => setChosen(e.target.value)}>
        {parcel.carriers.map((c) => (
          <option key={c.id} value={c.id}>
            {c.name}
          </option>
        ))}
        <option value="">{t('Another carrier, or somebody of the shop')}</option>
      </select>
    </Field>
  )
  if (carrierId) {
    return (
      <section className="card">
        <h3>{t('Send it')}</h3>
        {notice}
        {choice}
        <BookForm key={carrierId} order={order} online={online} parcel={parcel} carrierId={carrierId} onChanged={props.onChanged} />
      </section>
    )
  }
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        if (!courierId) localStorage.setItem('anyshop.carrier', carrier)
        send({ orderId: order.id, ...(courierId ? { courierId } : { carrier, ...(trackingCode.trim() && { trackingCode }) }), ...(arriveUntil && { arriveUntil }) })
      }}
    >
      <h3>{t('Send it')}</h3>
      {loadError !== undefined && (
        <p className="warning">
          {t('Your connected carriers could not be loaded.')}{' '}
          <button type="button" className="secondary" onClick={() => void reload()}>
            {t('Try again')}
          </button>
        </p>
      )}
      {choice}
      {notice}
      {online.due !== '0' && <p>{t('The carrier has to collect {due}.', { due: formatMoney(online.due, order.currency) })}</p>}
      <CourierSelect locationId={order.locationId} label={choice ? t('Somebody of the shop') : t('Who brings it')} nobody={t('A carrier')} value={courierId} onChange={setCourierId} error={fieldError(error, 'courierId')} />
      {!courierId && (
        <>
          <Field label={t('Carrier')} error={fieldError(error, 'carrier')}>
            <input value={carrier} onChange={(e) => setCarrier(e.target.value)} required maxLength={100} />
          </Field>
          <Field label={t('Tracking code (optional)')} error={fieldError(error, 'trackingCode')}>
            <input value={trackingCode} onChange={(e) => setTrackingCode(e.target.value)} maxLength={100} />
          </Field>
        </>
      )}
      <Field label={t('Arrives until (optional, otherwise from the settings)')} error={fieldError(error, 'arriveUntil')}>
        <input type="date" value={arriveUntil} onChange={(e) => setArriveUntil(e.target.value)} />
      </Field>
      <button disabled={busy || unanswered}>{courierId ? t('The goods are packed, and this person brings them') : t('The carrier has the goods')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

const stepNames = { Packed: t('Packed'), AtPlace: t('Arrived at a place on the way'), OutForDelivery: t('On the way to the door'), Delayed: t('It takes longer than planned') }

/** Tells the customer something about the way of the goods. */
function StepForm({ order, onChanged }: Props) {
  const isOnTheWay = order.online?.isOnTheWay
  const kinds = (isOnTheWay ? ['AtPlace', 'OutForDelivery', 'Delayed'] : ['Packed', 'Delayed']) as (keyof typeof stepNames)[]
  const [chosen, setChosen] = useState<keyof typeof stepNames>()
  const kind = chosen && kinds.includes(chosen) ? chosen : kinds[0]!
  const [place, setPlace] = useState('')
  const [note, setNote] = useState('')
  const [arriveUntil, setArriveUntil] = useState('')
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  return (
    <details>
      <summary>{t('Tell the customer how far it is')}</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const changed = await api.post<Order>(`/online-orders/${order.id}/steps`, { id, kind, ...(place.trim() && { place }), ...(note.trim() && { note }), ...(arriveUntil && { arriveUntil }) })
            setId(crypto.randomUUID())
            setPlace('')
            setNote('')
            setArriveUntil('')
            onChanged(changed)
          })
        }}
      >
        <Field label={t('What happened')} error={fieldError(error, 'kind')}>
          <select value={kind} onChange={(e) => setChosen(e.target.value as keyof typeof stepNames)}>
            {kinds.map((k) => (
              <option key={k} value={k}>
                {stepNames[k]}
              </option>
            ))}
          </select>
        </Field>
        {kind === 'AtPlace' && (
          <Field label={t('Where, for example the city')} error={fieldError(error, 'place')}>
            <input value={place} onChange={(e) => setPlace(e.target.value)} required maxLength={100} />
          </Field>
        )}
        <Field label={kind === 'Delayed' ? t('New date') : t('New date (optional)')} error={fieldError(error, 'arriveUntil')}>
          <input type="date" value={arriveUntil} onChange={(e) => setArriveUntil(e.target.value)} required={kind === 'Delayed'} />
        </Field>
        <Field label={t('Words for the customer (optional)')} error={fieldError(error, 'note')}>
          <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={200} />
        </Field>
        <button disabled={busy}>{t('Tell the customer')}</button>
        <ErrorBox error={error} />
      </form>
    </details>
  )
}

/** The way of the goods, as the customer sees it, and the map while somebody of the shop brings them. */
function Way(props: Props) {
  const { order, online } = props
  const user = useUser()
  const isOpen = order.status === 'Confirmed' && (order.fulfillmentStatus === 'Unfulfilled' || online.isOnTheWay)
  const hasCourier = online.shipments.some((s) => s.courier && s.status === 'OnTheWay')
  const [found, setFound] = useState<DeliveryMap>()
  useEffect(() => {
    if (!hasCourier || !can(user, 'ManageOnlineOrders')) return
    const load = () => void api.get<DeliveryMap>(`/online-orders/${order.id}/where`).then(setFound, () => undefined)
    load()
    const timer = setInterval(() => document.visibilityState === 'visible' && load(), 15_000)
    return () => clearInterval(timer)
  }, [hasCourier, order.id, user])
  return (
    <section>
      <h2>{t('The way of the order')}</h2>
      {online.arrives && (
        <p>
          {t('The customer expects it: {days}', { days: <strong>{describeDays(online.arrives)}</strong> })}{' '}
          {online.isLate && (
            <span className="state" data-tone="bad">
              {t('Late')}
            </span>
          )}
        </p>
      )}
      {hasCourier && found?.position && <DeliveryMapView shop={found.shop} door={found.door} position={found.position} tiles={found.tiles} label={t('Map with the order')} />}
      <Journey steps={online.journey} />
      <Messages messages={online.messages} />
      {isOpen && !online.marketplace && can(user, 'ManageOnlineOrders') && <StepForm {...props} />}
    </section>
  )
}

const newsNames: Record<string, string> = {
  Placed: t('Order received'),
  Paid: t('Money received'),
  ReadyForPickup: t('Ready to be picked up'),
  Sent: t('On its way'),
  Delivered: t('Delivered'),
  Cancelled: t('Cancelled'),
  Refunded: t('Money paid back'),
}

/** Somebody who calls and asks may have got a message, or not. */
function Messages({ messages }: { messages: CustomerMessage[] }) {
  if (messages.length === 0) return null
  return (
    <details>
      <summary>{t('Emails to the customer')}</summary>
      <ul>
        {messages.map((m) => (
          <li key={m.id}>
            {newsNames[m.news]}: {m.status === 'Sent' ? t('sent {time}', { time: formatTime(m.closedAt ?? m.createdAt) }) : m.status === 'Waiting' || m.status === 'Sending' ? t('goes out soon') : t('not sent')}
            {m.problem && <span className="muted"> {say(m.problem)}</span>}
          </li>
        ))}
      </ul>
    </details>
  )
}

function HandOverForm({ order, online, onChanged }: Props) {
  const { busy, error, run } = useAction()
  const shift = useShift(order.locationId, error)
  const pays = online.due !== '0'
  const payment = useCounterPayment(pays ? online.due : undefined, true)
  return (
    <form
      className="card"
      onKeyDown={keepEnter}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          onChanged(
            await api.post<Order>(`/online-orders/${order.id}/hand-over`, {
              expectedAmount: online.due,
              ...(pays && shift.id && { cashShiftId: shift.id }),
              ...(pays && payment.body),
            }),
          )
        })
      }}
    >
      <h3>{t('The customer is here')}</h3>
      {pays && (
        <>
          <p className="total">{t('{due} to pay', { due: formatMoney(online.due, order.currency) })}</p>
          <ShiftSelect shift={shift} />
          <CounterPayment payment={payment} currency={order.currency} error={error} />
        </>
      )}
      <button disabled={busy || (pays && !payment.isReady)}>
        {pays ? takeText(payment, t('Take cash and hand over'), t('The money arrived, hand over'), t('Everything is paid, hand over')) : t('Hand over')}
      </button>
      <ErrorBox error={error} />
    </form>
  )
}

/** A deposit, or everything, while the goods are still here. */
function MoneyForm({ order, online, onChanged }: Props) {
  const [amount, setAmount] = useState(online.dueNow !== '0' ? online.dueNow : online.due)
  const { busy, error, run } = useAction()
  const shift = useShift(order.locationId, error)
  const payment = useCounterPayment(isAmount(amount, currencyDecimals()) && amount !== '0' ? amount : undefined, true)
  return (
    <form
      className="card"
      onKeyDown={keepEnter}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/money`, { amount, expectedDue: online.due, ...(shift.id && { cashShiftId: shift.id }), ...payment.body })))
      }}
    >
      <Field label={t('What the customer pays now')} error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <ShiftSelect shift={shift} />
      <CounterPayment payment={payment} currency={order.currency} error={error} />
      <button disabled={busy || !payment.isReady}>{takeText(payment, t('Take the cash'), t('The money arrived'), t('Everything is paid'))}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function ShipmentCard(props: Props & { shipment: Shipment }) {
  const { order, shipment, onChanged } = props
  const user = useUser()
  const [reason, setReason] = useState('')
  const [collected, setCollected] = useState(shipment.toCollect)
  const [conditions, setConditions] = useState<Record<string, string>>({})
  const back = useOrderRequest('return', `/shipments/${shipment.id}/came-back`, props)
  const [courierId, setCourierId] = useState('')
  const { busy, error, run } = useAction()
  const report = (body: object) => void run(async () => onChanged(await api.post<Order>(`/shipments/${shipment.id}/report`, body)))
  const isOpen = shipment.closedAt === null && can(user, 'ManageOnlineOrders')
  // The marketplace says what became of it. Only the goods come back here.
  const isFollowed = props.online.marketplace?.isFollowed === true
  return (
    <section className="card">
      <h3>
        {shipment.courier ? t('Our own delivery') : shipment.carrier} {shipment.trackingCode}
      </h3>
      <p>
        <span className="state" data-tone={shipment.status === 'Failed' ? 'bad' : shipment.status === 'Delivered' ? 'good' : undefined}>
          {shipmentStates[shipment.status]}
        </span>{' '}
        <span className="muted">
          {t('Sent {sentAt} by', { sentAt: formatTime(shipment.sentAt) })}{' '}<ActorName actor={shipment.actor} />
          {shipment.courier && (
            <>
              . {t('Brought by')} <ActorName actor={shipment.courier} />
            </>
          )}
        </span>
      </p>
      {shipment.failureReason && <p>{t('Why it failed: {failureReason}', { failureReason: shipment.failureReason })}</p>}
      {isOpen && !isFollowed && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            report({ report: 'Delivered', ...(shipment.toCollect !== '0' && { collected }) })
          }}
        >
          {shipment.toCollect !== '0' && (
            <Field label={shipment.courier ? t('What the customer paid') : t('What the customer paid to the carrier')} error={fieldError(error, 'collected')}>
              <MoneyInput value={collected} onChange={setCollected} required />
            </Field>
          )}
          <button disabled={busy}>{t('Delivered')}</button>
        </form>
      )}
      {isOpen && !isFollowed && shipment.status === 'OnTheWay' && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            report({ report: 'Failed', reason })
          }}
        >
          <Field label={t('Or: why did it fail?')} error={fieldError(error, 'reason')}>
            <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} placeholder={t('Nobody at home')} />
          </Field>
          <button className="secondary" disabled={busy}>
            {t('The delivery failed')}
          </button>
        </form>
      )}
      {isOpen && shipment.status === 'Failed' && (
        <>
          {shipment.courier && <CourierSelect locationId={order.locationId} label={t('Who tries it again')} nobody={t('The same person')} value={courierId} onChange={setCourierId} error={fieldError(error, 'courierId')} />}
          {!isFollowed && <p>
            <button type="button" className="secondary" disabled={busy} onClick={() => report({ report: 'TryAgain', ...(courierId && { courierId }) })}>
              {shipment.courier ? t('Try it again') : t('The carrier tries again')}
            </button>
          </p>}
          <form
            onSubmit={(e) => {
              e.preventDefault()
              back.send({ lines: order.lines.map((l) => ({ orderLineId: l.id, quantity: l.quantity, condition: conditions[l.id] ?? 'Resellable' })) })
            }}
          >
            <h3>{t('The goods are back in the shop')}</h3>
            <p className="muted">{t('Only now they go back into stock. The order is then cancelled, and money that the customer paid is owed back.')}</p>
            {back.notice}
            <Conditions order={order} conditions={conditions} onChange={(id, condition) => setConditions((all) => ({ ...all, [id]: condition }))} />
            <button disabled={back.busy || back.unanswered}>{t('Close the delivery')}</button>
            <ErrorBox error={back.error} />
          </form>
        </>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

const tryStates = { Open: t('Not finished'), Paid: t('Paid'), Failed: t('Did not work'), Held: t('Paid, but the gateway keeps the money back'), Abandoned: t('No result') }
const wayBack = { Waiting: t('On its way back'), Done: t('Paid back'), Refused: t('The gateway refused it') }

/** What happened at the payment gateway, and the way back for the money. */
function GatewayCard(props: Props & { payment: GatewayPayment }) {
  const { order, online, payment, onChanged } = props
  const user = useUser()
  const refunds = online.gatewayRefunds.filter((r) => r.paymentId === payment.id)
  // Comparing is enough here. The server calculates what can really go back.
  const most = Number(payment.refundable) < Number(order.owed) ? payment.refundable : order.owed
  const [amount, setAmount] = useState(most)
  const { busy, error, unanswered, notice, send } = useOrderRequest('online refund', '/gateway-refunds', props)
  const decision = useSensitiveAction()
  const decide = (id: string, isPaidBack: boolean) =>
    void decision.run(async () => onChanged(await api.post<Order>(`/gateway-refunds/${id}/decide`, { isPaidBack })))
  const canRefund = payment.status === 'Paid' && most !== '0' && refunds.every((r) => r.status !== 'Waiting') && can(user, 'ApproveRefunds')
  return (
    <section className="card">
      <h3>
        {payment.gateway}: {tryStates[payment.status]}
      </h3>
      <p>
        {formatMoney(payment.status === 'Paid' ? payment.receivedAmount : payment.amount, order.currency)}, {formatTime(payment.startedAt)}
        {payment.number && <>{t(', number {number}', { number: payment.number })}</>}
      </p>
      {payment.detail && <p className="muted">{payment.detail}</p>}
      {refunds.map((refund) => (
        <div key={refund.id}>
          <p>
            {t('{span} {amount}, asked for by', { span: <span className="state" data-tone={refund.status === 'Done' ? 'good' : refund.needsPerson || refund.status === 'Refused' ? 'bad' : 'wait'}>
              {wayBack[refund.status]}
            </span>, amount: formatMoney(refund.amount, order.currency) })}{' '}<ActorName actor={refund.requestedBy} />, {formatTime(refund.requestedAt)}
          </p>
          {refund.detail && <p className="muted">{refund.detail}</p>}
          {refund.needsPerson && can(user, 'ApproveRefunds') && (
            <p>
              <button type="button" className="secondary" disabled={decision.busy} onClick={() => decide(refund.id, true)}>
                {t('The portal shows that it was paid back')}
              </button>{' '}
              <button type="button" className="secondary" disabled={decision.busy} onClick={() => decide(refund.id, false)}>
                {t('It was not paid back')}
              </button>
            </p>
          )}
        </div>
      ))}
      <ErrorBox error={decision.error} />
      {decision.dialog}
      {notice}
      {canRefund && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            send({ paymentId: payment.id, amount })
          }}
        >
          <Field label={t('Pay back the way it came')} error={fieldError(error, 'amount')}>
            <MoneyInput value={amount} onChange={setAmount} required />
          </Field>
          <button disabled={busy || unanswered}>{t('Pay back with {gateway}', { gateway: payment.gateway })}</button>
          <ErrorBox error={error} />
        </form>
      )}
    </section>
  )
}

function CancelForm({ order, onChanged }: Props) {
  const [reason, setReason] = useState('')
  const { busy, error, run } = useAction()
  return (
    <details>
      <summary>{t('Cancel this order')}</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/cancel`, { reason })))
        }}
      >
        <Field label={t('Reason. The customer sees it')} error={fieldError(error, 'reason')}>
          <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} />
        </Field>
        <button disabled={busy}>{t('Cancel the order')}</button>
        <ErrorBox error={error} />
      </form>
    </details>
  )
}

function KeepCard({ order, online, onChanged }: Props) {
  const { busy, error, run } = useAction()
  return (
    <section className="card">
      <h3>{t('Is this order real?')}</h3>
      <p>{t('Nobody has paid for it. Without a decision it ends {confirmBefore}, and its goods are free again.', { confirmBefore: formatTime(online.confirmBefore!) })}</p>
      <button type="button" disabled={busy} onClick={() => void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/keep`)))}>
        {t('Keep it')}
      </button>
      <ErrorBox error={error} />
    </section>
  )
}

/** Everything that people do with an order from the web shop. */
export function OnlineWork(given: Props) {
  const { order, online } = given
  // An answer that began before the last change would bring the old order back.
  const changes = useRef(0)
  const { onChanged: tell } = given
  const onChanged = useCallback((next: Order) => (changes.current++, tell(next)), [tell])
  const props = { ...given, onChanged }
  const user = useUser()
  const { contact } = online
  const refresh = useCallback(() => {
    const before = changes.current
    void api.get<Order>(`/orders/${order.id}`).then(
      (next) => before === changes.current && tell(next),
      () => undefined,
    )
  }, [order.id, tell])
  const isPacked = order.fulfillmentStatus !== 'Unfulfilled'
  const isOpen = order.status === 'Confirmed'
  const waitsForMoney = online.deposit !== '0' ? !online.isDepositPaid : online.payment !== 'OnReceipt' && online.due !== '0'
  const isFollowed = online.marketplace?.isFollowed === true
  const manages = can(user, 'ManageOnlineOrders') && !isFollowed
  const [paysNow, setPaysNow] = useState(waitsForMoney && online.payment === 'OnReceipt')
  // Money goes back the way it came. After a refusal, it can go to a bank account.
  const canUseBank = !online.gatewayPayments.some((p) => p.refundable !== '0' && !online.gatewayRefunds.some((r) => r.paymentId === p.id && r.status === 'Refused'))
  return (
    <>
      <h2>{t('Customer')}</h2>
      <dl>
        <dt>{t('Name')}</dt>
        <dd>{contact.name}</dd>
        {!contact.isRemoved && (
          <>
            <dt>{t('Phone')}</dt>
            <dd>{contact.isMasked || contact.phone.includes('*') ? contact.phone : <a href={`tel:${contact.phone}`}>{contact.phone}</a>}</dd>
          </>
        )}
        {contact.email && (
          <>
            <dt>{t('Email')}</dt>
            <dd>{contact.email}</dd>
          </>
        )}
        {contact.address && (
          <>
            <dt>{t('Address')}</dt>
            <dd className="lines">{contact.address}</dd>
          </>
        )}
        {contact.note && (
          <>
            <dt>{t('Note')}</dt>
            <dd className="lines">{contact.note}</dd>
          </>
        )}
        {online.source !== 'Web' && (
          <>
            <dt>{t('Came from')}</dt>
            <dd>{sourceNames[online.source]}</dd>
          </>
        )}
        <dt>{t('Wants')}</dt>
        <dd>
          {online.delivery === 'Pickup' ? t('To pick it up') : `${t('Delivery')}${online.deliveryFee === '0' ? '' : `, ${formatMoney(online.deliveryFee, order.currency)}`}`};{' '}
          {{ BankTransfer: t('pays by bank transfer'), Online: t('pays online'), OnReceipt: online.marketplace ? t('the marketplace takes the money') : t('pays on receipt') }[online.payment]}
        </dd>
        {isOpen && online.due !== '0' && (
          <>
            <dt>{t('Still to pay')}</dt>
            <dd>
              {formatMoney(online.due, order.currency)}
              {online.payBefore && ' ' + t('until {payBefore}', { payBefore: formatTime(online.payBefore) })}
            </dd>
          </>
        )}
        {online.deposit !== '0' && (
          <>
            <dt>{t('Deposit')}</dt>
            <dd>
              {formatMoney(online.deposit, order.currency)}{' '}
              <span className="state" data-tone={online.isDepositPaid ? 'good' : 'wait'}>
                {online.isDepositPaid ? t('Paid') : t('Not paid yet')}
              </span>
            </dd>
          </>
        )}
        {online.waitsFor && isOpen && !isPacked && (
          <>
            <dt>{t('Goods should come')}</dt>
            <dd>{formatDate(online.waitsFor)}</dd>
          </>
        )}
        {online.cancelReason && (
          <>
            <dt>{t('Cancelled because')}</dt>
            <dd>{online.cancelReason}</dd>
          </>
        )}
      </dl>
      {contact.isMasked && !contact.isRemoved && <p className="muted">{t('Your role does not show the full contact details.')}</p>}
      {online.marketplace && (
        <p className="notice">
          {t('Order {number} at {name}.', { number: online.marketplace.number, name: `${sourceNames[online.source]}, ${online.marketplace.name}` })}{' '}
          {isFollowed && t('Pack it and print its label there. Sending, cancelling and taking back happen there too, and this page follows by itself.')} {online.marketplace.problem && say(online.marketplace.problem)}
        </p>
      )}
      <div className="columns">
        {online.confirmBefore && manages && <KeepCard {...props} />}
        {online.bookings.map((booking) => (
          <BookingCard key={booking.id} order={order} booking={booking} onChanged={onChanged} onRefresh={refresh} />
        ))}
        {isOpen && !isPacked && !online.isBooked && !waitsForMoney && online.missesGoods && manages && (
          <p className="notice">{t('Some of the goods are not there yet, or belong to orders that came earlier. This order can go out when more arrive.')}</p>
        )}
        {isOpen && !isPacked && !online.isBooked && !waitsForMoney && !online.missesGoods && manages && (online.delivery === 'Delivery' ? <SendForm {...props} /> : <HandOverForm {...props} />)}
        {isOpen && !isPacked && !online.isBooked && online.due !== '0' && manages && (
          <details open={paysNow} onToggle={(e) => setPaysNow(e.currentTarget.open)}>
            <summary>{t('The customer pays something now')}</summary>
            {paysNow && <MoneyForm key={online.due} {...props} />}
          </details>
        )}
        {online.shipments.map((shipment) => (
          <ShipmentCard key={shipment.id} {...props} shipment={shipment} />
        ))}
        {can(user, 'ConfirmPayments') && online.payment === 'BankTransfer' && (
          <details open={waitsForMoney}>
            <summary>{waitsForMoney ? t('Did the money arrive?') : t('More money arrived')}</summary>
            <TransferForm key={online.due} {...props} />
          </details>
        )}
        {online.gatewayPayments.map((payment) => (
          <GatewayCard key={`${payment.id} ${order.owed} ${online.gatewayRefunds.length}`} {...props} payment={payment} />
        ))}
        <BankRefunds order={order} onChanged={onChanged} canAsk={canUseBank} />
      </div>
      <Way {...props} />
      {isOpen && !isPacked && !online.isBooked && manages && <CancelForm {...props} />}
      {!isOpen && !contact.isRemoved && can(user, 'ViewContacts') && <RemoveDetails order={order} onChanged={onChanged} />}
    </>
  )
}
