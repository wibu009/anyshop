import type { OrderSummary } from '../types'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatMoney, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'

export function OrdersPage() {
  const orders = usePages<OrderSummary>('/orders', (o) => o.id)
  return (
    <>
      <h1>Orders</h1>
      <ErrorBox error={orders.error} />
      {orders.items?.length === 0 && <p>Nothing has been sold yet.</p>}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Number</th>
              <th>Time</th>
              <th>From</th>
              <th>Order</th>
              <th>Payment</th>
              <th className="number">Total</th>
              <th>Sold by</th>
            </tr>
          </thead>
          <tbody>
            {orders.items?.map((order) => (
              <tr key={order.id}>
                <td>
                  <a href={`#/orders/${order.id}`}>{order.number}</a>
                </td>
                <td>{formatTime(order.createdAt)}</td>
                <td>{order.channel === 'Online' ? 'Web shop' : 'Counter'}</td>
                <td>
                  <span className="state" data-tone={order.status === 'Completed' ? 'good' : order.status === 'Cancelled' ? undefined : 'wait'}>
                    {order.status}
                  </span>
                </td>
                <td>
                  <span className="state" data-tone={{ Paid: 'good', Unpaid: 'wait', PartiallyPaid: 'wait' }[order.paymentStatus]}>
                    {order.paymentStatus.replace(/(?<=[a-z])(?=[A-Z])/g, ' ')}
                  </span>
                </td>
                <td className="number">{formatMoney(order.total, order.currency)}</td>
                <td>
                  <ActorName actor={order.actor} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={orders} />
    </>
  )
}
