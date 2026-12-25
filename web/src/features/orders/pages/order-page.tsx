import { describeParts, formatPrice, formatQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { ReturnForm } from '../return-form'
import { OrderInvoices } from '../../accounting/invoices'
import { can, useUser } from '../../account/user-context'
import { OnlineWork } from '../../online/online-work'
import { BankRefunds, RemoveDetails } from '../../payments/bank-refunds'
import { methods } from '../../payments/methods'
import { locationName } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import type { Order, OrderLine } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const conditions: Record<string, string> = { Resellable: t('back in stock'), Damaged: t('damaged') }

function returnedText(line: OrderLine) {
  if (line.returnedQuantity === '0') return '—'
  return line.returnableQuantity === '0' ? t('Returned') : t('{quantity} returned', { quantity: formatQuantity(line.returnedQuantity, line.unit) })
}

export function OrderPage({ id }: { id: string }) {
  const { data: loaded, error, reload } = useLoad<Order>(`/orders/${id}`)
  // Work on an online order answers with the order as it is then.
  const [changed, setChanged] = useState<Order>()
  const order = changed ?? loaded
  const user = useUser()
  const locations = useLoad<Location[]>('/locations')
  const [message, setMessage] = useState('')
  if (!order) return <ErrorBox error={error} />

  const lineName = (lineId: string) => order.lines.find((l) => l.id === lineId)?.productName
  const change = order.payments.find((p) => p.change !== null)

  return (
    <>
      <h1>{t('Order {number}', { number: order.number })}</h1>
      <ErrorBox error={error} />
      <dl>
        <dt>{t('Time')}</dt>
        <dd>{formatTime(order.createdAt)}</dd>
        {locations.data && locations.data.length > 1 && (
          <>
            <dt>{t('Location')}</dt>
            <dd>{locationName(locations.data, order.locationId)}</dd>
          </>
        )}
        {!order.online && (
          <>
            <dt>{order.offline ? t('Sent by') : t('Sold by')}</dt>
            <dd>
              <ActorName actor={order.actor} />
              {order.offline && `, ${formatTime(order.offline.receivedAt)}`}
            </dd>
          </>
        )}
        {order.offline && (
          <>
            <dt>{t('Sold without a connection')}</dt>
            <dd>
              {t('By')}{' '}<ActorName actor={order.offline.soldBy} />{' '}{t('at {till}, as the till says', { till: order.offline.till })}
            </dd>
          </>
        )}
        {order.customer && (
          <>
            <dt>{t('Customer')}</dt>
            <dd>{can(user, 'ManageCustomers') ? <a href={`#/customers/${order.customer.id}`}>{order.customer.name}</a> : order.customer.name}</dd>
          </>
        )}
        {order.customer && order.due !== '0' && (
          <>
            <dt>{t('Still to pay')}</dt>
            <dd>
              {formatMoney(order.due, order.currency)} {can(user, 'Sell') && <a href={`#/pay/${order.customer.id}`}>{t('Take the money')}</a>}
            </dd>
          </>
        )}
        <dt>{t('Order status')}</dt>
        <dd>{say(order.status)}</dd>
        <dt>{t('Payment status')}</dt>
        <dd>{say(order.paymentStatus)}</dd>
        <dt>{t('Fulfillment status')}</dt>
        <dd>{say(order.fulfillmentStatus)}</dd>
        {order.exchangedFrom && (
          <>
            <dt>{t('Exchanged for goods from')}</dt>
            <dd>
              <a href={`#/orders/${order.exchangedFrom.id}`}>{order.exchangedFrom.number}</a>
            </dd>
          </>
        )}
        {order.discount !== '0' && (
          <>
            <dt>{t('Before discounts')}</dt>
            <dd>{formatMoney(order.subtotal, order.currency)}</dd>
            <dt>{t('Discounts')}</dt>
            <dd>
              {formatMoney(order.discount, order.currency)}
              {order.discountReason && ` (${order.discountReason})`}
            </dd>
          </>
        )}
        {order.points && order.points.spent > 0 && (
          <>
            <dt>{t('Points used')}</dt>
            <dd>{t('{points} points for {discount}', { points: formatNumber(String(order.points.spent)), discount: formatMoney(order.points.discount, order.currency) })}</dd>
          </>
        )}
        {order.points && (
          <>
            <dt>{t('Points earned')}</dt>
            <dd>{t('{earned}, and the customer has {balance} now', { earned: formatNumber(String(order.points.earned)), balance: formatNumber(String(order.points.balance)) })}</dd>
          </>
        )}
        {order.rules.length > 0 && (
          <>
            <dt>{t('Rules of the shop')}</dt>
            <dd>
              {order.rules.map((rule) => (
                <div key={rule.key}>
                  {rule.name}
                  {rule.code && ` (${rule.code})`}
                  {rule.amount !== '0' && `, −${formatMoney(rule.amount, order.currency)}`}
                  {rule.text && `: ${rule.text}`}
                  {rule.do === 'Confirm' && ' ' + t('(confirmed)')}
                </div>
              ))}
            </dd>
          </>
        )}
        {order.tax !== '0' && (
          <>
            <dt>{t('Tax {part}', { part: order.pricesIncludeTax ? t('included') : t('added') })}</dt>
            <dd>{formatMoney(order.tax, order.currency)}</dd>
          </>
        )}
        <dt>{t('Total')}</dt>
        <dd>{formatMoney(order.total, order.currency)}</dd>
        {change?.cashReceived && change.change && (
          <>
            <dt>{t('Cash received and change')}</dt>
            <dd>
              {t('{cashReceived}, {change} back', { cashReceived: formatMoney(change.cashReceived, order.currency), change: formatMoney(change.change, order.currency) })}
            </dd>
          </>
        )}
        {order.returnableUntil && (
          <>
            <dt>{t('Goods can come back until')}</dt>
            <dd>{formatTime(order.returnableUntil)}</dd>
          </>
        )}
      </dl>
      <p>
        <a href={`#/receipt/${order.id}`}>{t('Print the receipt')}</a>
      </p>

      {order.online && <OnlineWork order={order} online={order.online} onChanged={setChanged} />}
      {!order.online && (order.owed !== '0' || order.refundRequests.length > 0) && (
        <>
          <h2>{t('Money to pay back')}</h2>
          <div className="columns">
            <BankRefunds order={order} onChanged={setChanged} />
          </div>
          {order.owed === '0' && order.refundRequests.some((r) => r.destination) && can(user, 'ViewContacts') && <RemoveDetails order={order} onChanged={setChanged} />}
        </>
      )}

      {!order.online && order.owed === '0' && !order.refundRequests.some((r) => r.destination) && order.lines.some((l) => l.note) && can(user, 'ViewContacts') && <RemoveDetails order={order} onChanged={setChanged} />}

      <h2>{t('Products')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Returned')}</th>
              <th>{t('Product')}</th>
              <th>{t('SKU')}</th>
              <th className="number">{t('Quantity')}</th>
              <th className="number">{t('Price')}</th>
              <th className="number">{t('Line total')}</th>
              <th className="number">{t('Cost per piece')}</th>
              <th className="number">{t('Profit at sale')}</th>
            </tr>
          </thead>
          <tbody>
            {order.lines.map((line) => (
              <tr key={line.id}>
                <td>{returnedText(line)}</td>
                <td>
                  {line.productName}
                  <div className="muted">{[line.options, line.serial && t('Serial number: {serial}', { serial: line.serial })].filter(Boolean).join(', ')}</div>
                  {line.parts.length > 0 && <div className="muted">{t('With {parts}', { parts: describeParts(line.parts) })}</div>}
                  {line.note && <div>“{line.note}”</div>}
                </td>
                <td>{line.sku}</td>
                <td className="number">{formatQuantity(line.quantity, line.unit)}</td>
                <td className="number">{formatPrice(line.unitPrice, line.unit)}</td>
                <td className="number">{formatMoney(line.lineTotal)}</td>
                <td className="number">{line.unitCost ? formatMoney(line.unitCost) : '—'}</td>
                <td className="number">{line.profit ? formatMoney(line.profit) : '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {message && (
        <div className="success" role="status">
          {message}
        </div>
      )}
      {can(user, 'TakeReturns') && order.fulfillmentStatus === 'Fulfilled' && !order.online?.isOnTheWay && order.lines.some((l) => l.returnableQuantity !== '0') && (
        <>
          <h2>{t('Return or exchange')}</h2>
          <ReturnForm
            key={order.lines.map((l) => l.returnedQuantity).join()}
            order={order}
            onSaved={(text) => {
              setMessage(text)
              setChanged(undefined)
              void reload()
            }}
          />
        </>
      )}

      <OrderInvoices key={`${order.fulfillmentStatus} ${order.returns.length}`} orderId={order.id} hasGoods={order.fulfillmentStatus !== 'Unfulfilled' && !order.online?.isOnTheWay} />

      <h2>{t('Payments and refunds')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Time')}</th>
              <th>{t('Kind')}</th>
              <th>{t('Method')}</th>
              <th className="number">{t('Amount')}</th>
              <th>{t('By')}</th>
            </tr>
          </thead>
          <tbody>
            {[
              ...order.payments.map((p) => ({ ...p, kind: t('Payment'), sign: '' })),
              ...order.refunds.map((r) => ({ ...r, reference: null, kind: t('Refund'), sign: '−' })),
            ].map((m) => (
              <tr key={m.id}>
                <td>{formatTime(m.createdAt)}</td>
                <td>{m.kind}</td>
                <td>
                  {methods[m.method] ?? m.method}
                  {m.reference && <div className="muted">{m.reference}</div>}
                </td>
                <td className="number">
                  {m.sign}
                  {formatMoney(m.amount, order.currency)}
                </td>
                <td>
                  <ActorName actor={m.actor} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {order.returns.length > 0 && (
        <>
          <h2>{t('Returns')}</h2>
          <ul>
            {order.returns.map((r) => (
              <li key={r.id}>
                {formatTime(r.createdAt)}:{' '}
                {r.lines
                  .map((l) => `${formatQuantity(l.quantity, order.lines.find((x) => x.id === l.orderLineId)?.unit)} × ${lineName(l.orderLineId)} (${conditions[l.condition] ?? l.condition})`)
                  .join(', ')}
                {r.locationId !== order.locationId && ` ${t('at {place}', { place: locationName(locations.data, r.locationId) ?? '' })}`}
                {t(', {amount}, taken back by', { amount: formatMoney(r.amount, order.currency) })}{' '}<ActorName actor={r.actor} />
                {r.exchangedFor && (
                  <>
                    {t(', exchanged for {link}', { link: <a href={`#/orders/${r.exchangedFor.id}`}>{r.exchangedFor.number}</a> })}
                  </>
                )}
              </li>
            ))}
          </ul>
        </>
      )}
    </>
  )
}
