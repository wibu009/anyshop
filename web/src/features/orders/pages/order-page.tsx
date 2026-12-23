import { useState } from 'react'
import type { Order } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'

interface ReturnBody {
  orderId: string
  orderLineIds: string[]
}

export function OrderPage({ id }: { id: string }) {
  const { data: order, error, reload } = useLoad<Order>(`/orders/${id}`)
  const goodsReturn = useSafeSubmit<ReturnBody, Order>(`return of order ${id}`, '/returns')
  const [chosen, setChosen] = useState<string[]>([])
  const [returned, setReturned] = useState(false)
  if (!order) return <ErrorBox error={error} />

  const done = () => {
    setChosen([])
    setReturned(true)
    void reload()
  }
  const isReturned = (lineId: string) => order.lines.some((l) => l.id === lineId && l.returnedQuantity !== '0')
  const canReturn = order.lines.some((l) => !isReturned(l.id))
  const lineName = (lineId: string) => order.lines.find((l) => l.id === lineId)?.productName

  return (
    <>
      <h1>Order {order.number}</h1>
      <ErrorBox error={error} />
      <dl>
        <dt>Time</dt>
        <dd>{formatTime(order.createdAt)}</dd>
        <dt>Sold by</dt>
        <dd>
          <ActorName actor={order.actor} />
        </dd>
        <dt>Order status</dt>
        <dd>{order.status}</dd>
        <dt>Payment status</dt>
        <dd>{order.paymentStatus}</dd>
        <dt>Fulfillment status</dt>
        <dd>{order.fulfillmentStatus}</dd>
        <dt>Total</dt>
        <dd>{formatMoney(order.total, order.currency)}</dd>
      </dl>

      <h2>Products</h2>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          setReturned(false)
          void goodsReturn.submit({ orderId: id, orderLineIds: chosen }, done)
        }}
      >
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Return</th>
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
                  <td>
                    {isReturned(line.id) ? (
                      'Returned'
                    ) : (
                      <input
                        type="checkbox"
                        aria-label={`Return ${line.productName}`}
                        checked={chosen.includes(line.id)}
                        disabled={goodsReturn.busy || goodsReturn.unanswered}
                        onChange={(e) =>
                          setChosen((all) => (e.target.checked ? [...all, line.id] : all.filter((x) => x !== line.id)))
                        }
                      />
                    )}
                  </td>
                  <td>{line.productName}</td>
                  <td>{line.sku}</td>
                  <td className="number">{formatNumber(line.quantity)}</td>
                  <td className="number">{formatMoney(line.unitPrice)}</td>
                  <td className="number">{formatMoney(line.lineTotal)}</td>
                  <td className="number">{formatMoney(line.unitCost)}</td>
                  <td className="number">{formatMoney(line.profit)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {goodsReturn.unanswered && (
          <UnansweredNotice what="return" onRetry={() => void goodsReturn.retry(done)} onDiscard={goodsReturn.discard} />
        )}
        <ErrorBox error={goodsReturn.error} />
        {returned && (
          <div className="success" role="status">
            Goods are back in stock and the cash is refunded.
          </div>
        )}
        {canReturn && (
          <>
            <p className="muted">
              Return only goods that can be sold again. A product is returned with its whole quantity, and its full price
              is refunded in cash.
            </p>
            <button disabled={chosen.length === 0 || goodsReturn.busy || goodsReturn.unanswered}>
              Take back and refund cash
            </button>
          </>
        )}
      </form>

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
              ...order.refunds.map((r) => ({ ...r, kind: 'Refund', sign: '−' })),
            ].map((m) => (
              <tr key={m.id}>
                <td>{formatTime(m.createdAt)}</td>
                <td>{m.kind}</td>
                <td>{m.method}</td>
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
                {formatTime(r.createdAt)}: {r.lines.map((l) => `${formatNumber(l.quantity)} × ${lineName(l.orderLineId)}`).join(', ')},
                taken back by <ActorName actor={r.actor} />
              </li>
            ))}
          </ul>
        </>
      )}
    </>
  )
}
