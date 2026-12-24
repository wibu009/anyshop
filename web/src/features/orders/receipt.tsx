import type { Order, OrderLine, Payment } from './types'
import { formatMoney, formatNumber, formatTime, shopName } from '../../shared/lib/format'

const widths: Record<string, string> = { '58 mm': '48mm', '80 mm': '72mm', A4: '180mm' }

/** What a receipt shows. A sale without a connection has nothing else yet. */
export type ReceiptOrder = Pick<Order, 'number' | 'currency' | 'total' | 'createdAt' | 'discount' | 'tax' | 'returnableUntil' | 'exchangedFrom'> & {
  /** Receipts that a till saved before the shop had rules have none. */
  rules?: Order['rules']
  lines: Pick<OrderLine, 'id' | 'productName' | 'options' | 'serial' | 'quantity' | 'unitPrice' | 'discount' | 'orderDiscount' | 'lineTotal'>[]
  payments: Pick<Payment, 'id' | 'method' | 'amount' | 'cashReceived' | 'change'>[]
}

export interface ReceiptTexts {
  paper: string
  header: string
  footer: string
}

/** The receipt of an order, as wide as the shop's paper. The browser prints it, so any printer works. */
export function Receipt({ order, texts }: { order: ReceiptOrder; texts: ReceiptTexts }) {
  const money = (value: string) => formatMoney(value, order.currency)
  return (
    <article className="receipt" style={{ width: widths[texts.paper] ?? '72mm' }} aria-label="Receipt">
      <h2>{shopName()}</h2>
      <p className="lines">{texts.header}</p>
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
          {order.rules
            ?.filter((rule) => rule.amount !== '0')
            .map((rule) => (
              <tr key={rule.key}>
                <td>{rule.name}</td>
                <td className="number">−{money(rule.amount)}</td>
              </tr>
            ))}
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
      <p className="lines">{texts.footer}</p>
    </article>
  )
}
