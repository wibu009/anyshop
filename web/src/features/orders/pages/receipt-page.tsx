import type { Order } from '../types'
import type { Setting } from '../../configuration/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime, shopName } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'

const widths: Record<string, string> = { '58 mm': '48mm', '80 mm': '72mm', A4: '180mm' }

/** The receipt of an order, as wide as the shop's paper. The browser prints it, so any printer works. */
export function ReceiptPage({ id }: { id: string }) {
  const { data: order, error } = useLoad<Order>(`/orders/${id}`)
  const settings = useLoad<Setting[]>('/configuration/settings')
  if (!order || !settings.data) return <ErrorBox error={error ?? settings.error} />

  const text = (key: string) => String(settings.data?.find((s) => s.key === key)?.value ?? '')
  const money = (value: string) => formatMoney(value, order.currency)
  return (
    <>
      <p className="no-print">
        <button type="button" onClick={() => window.print()}>
          Print
        </button>{' '}
        <a href={`#/orders/${order.id}`}>Back to the order</a>
      </p>
      <article className="receipt" style={{ width: widths[text('receipt-paper')] ?? '72mm' }} aria-label="Receipt">
        <h2>{shopName()}</h2>
        <p className="lines">{text('receipt-header')}</p>
        <p>
          {order.number}, {formatTime(order.createdAt)}
          {order.exchangedFrom && <>, exchange for {order.exchangedFrom.number}</>}
        </p>
        <table>
          <tbody>
            {order.lines.map((line) => (
              <tr key={line.id}>
                <td>
                  {line.productName}
                  {line.options && <div>{line.options}</div>}
                  {line.serial && <div>S/N {line.serial}</div>}
                  <div>
                    {formatNumber(line.quantity)} × {formatMoney(line.unitPrice)}
                  </div>
                  {line.discount !== '0' && <div>Discount −{formatMoney(line.discount)}</div>}
                  {line.orderDiscount !== '0' && <div>Part of the order discount −{formatMoney(line.orderDiscount)}</div>}
                </td>
                <td className="number">{formatMoney(line.lineTotal)}</td>
              </tr>
            ))}
          </tbody>
          <tfoot>
            {order.discount !== '0' && (
              <tr>
                <td>Saved</td>
                <td className="number">{money(order.discount)}</td>
              </tr>
            )}
            <tr className="total">
              <td>Total</td>
              <td className="number">{money(order.total)}</td>
            </tr>
            {order.tax !== '0' && (
              <tr>
                <td>Tax in the total</td>
                <td className="number">{money(order.tax)}</td>
              </tr>
            )}
            {order.payments.map((p) => (
              <tr key={p.id}>
                <td>{p.method === 'Exchange' ? 'Paid with returned goods' : 'Cash'}</td>
                <td className="number">{money(p.cashReceived ?? p.amount)}</td>
              </tr>
            ))}
            {order.payments.map(
              (p) =>
                p.change && (
                  <tr key={p.id}>
                    <td>Change</td>
                    <td className="number">{money(p.change)}</td>
                  </tr>
                ),
            )}
          </tfoot>
        </table>
        {order.returnableUntil && <p>Returns until {formatTime(order.returnableUntil)}</p>}
        <p className="lines">{text('receipt-footer')}</p>
      </article>
    </>
  )
}
