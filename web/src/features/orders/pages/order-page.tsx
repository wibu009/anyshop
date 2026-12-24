import { useState } from 'react'
import { ReturnForm } from '../return-form'
import { can, useUser } from '../../account/user-context'
import { OnlineWork } from '../../online/online-work'
import type { Order, OrderLine } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'

const methods: Record<string, string> = { BankTransfer: 'Bank transfer', CashOnDelivery: 'Cash to the carrier', Gateway: 'Online' }
const conditions: Record<string, string> = { Resellable: 'back in stock', Damaged: 'damaged' }

function returnedText(line: OrderLine) {
  if (line.returnedQuantity === '0') return '—'
  return line.returnableQuantity === '0' ? 'Returned' : `${formatNumber(line.returnedQuantity)} returned`
}

export function OrderPage({ id }: { id: string }) {
  const { data: loaded, error, reload } = useLoad<Order>(`/orders/${id}`)
  // Work on an online order answers with the order as it is then.
  const [changed, setChanged] = useState<Order>()
  const order = changed ?? loaded
  const user = useUser()
  const [message, setMessage] = useState('')
  if (!order) return <ErrorBox error={error} />

  const lineName = (lineId: string) => order.lines.find((l) => l.id === lineId)?.productName
  const change = order.payments.find((p) => p.change !== null)

  return (
    <>
      <h1>Order {order.number}</h1>
      <ErrorBox error={error} />
      <dl>
        <dt>Time</dt>
        <dd>{formatTime(order.createdAt)}</dd>
        {!order.online && (
          <>
            <dt>{order.offline ? 'Sent by' : 'Sold by'}</dt>
            <dd>
              <ActorName actor={order.actor} />
              {order.offline && `, ${formatTime(order.offline.receivedAt)}`}
            </dd>
          </>
        )}
        {order.offline && (
          <>
            <dt>Sold without a connection</dt>
            <dd>
              By <ActorName actor={order.offline.soldBy} /> at {order.offline.till}, as the till says
            </dd>
          </>
        )}
        <dt>Order status</dt>
        <dd>{order.status}</dd>
        <dt>Payment status</dt>
        <dd>{order.paymentStatus}</dd>
        <dt>Fulfillment status</dt>
        <dd>{order.fulfillmentStatus}</dd>
        {order.exchangedFrom && (
          <>
            <dt>Exchanged for goods from</dt>
            <dd>
              <a href={`#/orders/${order.exchangedFrom.id}`}>{order.exchangedFrom.number}</a>
            </dd>
          </>
        )}
        {order.discount !== '0' && (
          <>
            <dt>Before discounts</dt>
            <dd>{formatMoney(order.subtotal, order.currency)}</dd>
            <dt>Discounts</dt>
            <dd>
              {formatMoney(order.discount, order.currency)}
              {order.discountReason && ` (${order.discountReason})`}
            </dd>
          </>
        )}
        {order.rules.length > 0 && (
          <>
            <dt>Rules of the shop</dt>
            <dd>
              {order.rules.map((rule) => (
                <div key={rule.key}>
                  {rule.name}
                  {rule.amount !== '0' && `, −${formatMoney(rule.amount, order.currency)}`}
                  {rule.text && `: ${rule.text}`}
                  {rule.do === 'Confirm' && ' (confirmed)'}
                </div>
              ))}
            </dd>
          </>
        )}
        {order.tax !== '0' && (
          <>
            <dt>Tax {order.pricesIncludeTax ? 'included' : 'added'}</dt>
            <dd>{formatMoney(order.tax, order.currency)}</dd>
          </>
        )}
        <dt>Total</dt>
        <dd>{formatMoney(order.total, order.currency)}</dd>
        {change?.cashReceived && change.change && (
          <>
            <dt>Cash received and change</dt>
            <dd>
              {formatMoney(change.cashReceived, order.currency)}, {formatMoney(change.change, order.currency)} back
            </dd>
          </>
        )}
        {order.returnableUntil && (
          <>
            <dt>Goods can come back until</dt>
            <dd>{formatTime(order.returnableUntil)}</dd>
          </>
        )}
      </dl>
      <p>
        <a href={`#/receipt/${order.id}`}>Print the receipt</a>
      </p>

      {order.online && <OnlineWork order={order} online={order.online} onChanged={setChanged} />}

      <h2>Products</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Returned</th>
              <th>Product</th>
              <th>SKU</th>
              <th className="number">Quantity</th>
              <th className="number">Price</th>
              <th className="number">Line total</th>
              <th className="number">Cost per piece</th>
              <th className="number">Profit at sale</th>
            </tr>
          </thead>
          <tbody>
            {order.lines.map((line) => (
              <tr key={line.id}>
                <td>{returnedText(line)}</td>
                <td>
                  {line.productName}
                  <div className="muted">{[line.options, line.serial && `Serial number: ${line.serial}`].filter(Boolean).join(', ')}</div>
                </td>
                <td>{line.sku}</td>
                <td className="number">{formatNumber(line.quantity)}</td>
                <td className="number">{formatMoney(line.unitPrice)}</td>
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
          <h2>Return or exchange</h2>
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

      <h2>Payments and refunds</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Time</th>
              <th>Kind</th>
              <th>Method</th>
              <th className="number">Amount</th>
              <th>By</th>
            </tr>
          </thead>
          <tbody>
            {[
              ...order.payments.map((p) => ({ ...p, kind: 'Payment', sign: '' })),
              ...order.refunds.map((r) => ({ ...r, reference: null, kind: 'Refund', sign: '−' })),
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
          <h2>Returns</h2>
          <ul>
            {order.returns.map((r) => (
              <li key={r.id}>
                {formatTime(r.createdAt)}:{' '}
                {r.lines
                  .map((l) => `${formatNumber(l.quantity)} × ${lineName(l.orderLineId)} (${conditions[l.condition] ?? l.condition})`)
                  .join(', ')}
                , {formatMoney(r.amount, order.currency)}, taken back by <ActorName actor={r.actor} />
                {r.exchangedFor && (
                  <>
                    , exchanged for <a href={`#/orders/${r.exchangedFor.id}`}>{r.exchangedFor.number}</a>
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
