import type { Order } from '../api'
import { useLoad } from '../hooks'
import { ErrorBox, formatMoney, formatNumber, formatTime } from '../ui'

export function OrderPage({ id }: { id: string }) {
  const { data: order, error } = useLoad<Order>(`/orders/${id}`)
  if (!order) return <ErrorBox error={error} />
  return (
    <>
      <h1>Order {order.number}</h1>
      <dl>
        <dt>Time</dt>
        <dd>{formatTime(order.createdAt)}</dd>
        <dt>Order status</dt>
        <dd>{order.status}</dd>
        <dt>Payment status</dt>
        <dd>{order.paymentStatus}</dd>
        <dt>Total</dt>
        <dd>{formatMoney(order.total, order.currency)}</dd>
      </dl>
      <h2>Products</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Product</th>
              <th>SKU</th>
              <th className="number">Quantity</th>
              <th className="number">Price</th>
              <th className="number">Line total</th>
            </tr>
          </thead>
          <tbody>
            {order.lines.map((line) => (
              <tr key={line.id}>
                <td>{line.productName}</td>
                <td>{line.sku}</td>
                <td className="number">{formatNumber(line.quantity)}</td>
                <td className="number">{formatMoney(line.unitPrice)}</td>
                <td className="number">{formatMoney(line.lineTotal)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
