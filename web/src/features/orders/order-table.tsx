import type { OrderSummary } from './types'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'

export function OrderTable({ orders }: { orders: OrderSummary[] }) {
  return (
    <div className="table orders">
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
          {orders.map((order) => (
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
  )
}
