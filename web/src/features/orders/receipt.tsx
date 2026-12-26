import { describeParts, formatPrice, formatQuantity } from '../../shared/lib/units'
import type { Order, OrderLine, Payment } from './types'
import { methods } from '../payments/methods'
import { formatMoney, formatNumber, formatTime, shopName } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

const widths: Record<string, string> = { '58 mm': '48mm', '80 mm': '72mm', A4: '180mm' }

export const receiptWidth = (paper: string) => (paper === 'A4' ? '72mm' : (widths[paper] ?? '72mm'))

/** What a receipt shows. A sale without a connection has nothing else yet. */
export type ReceiptOrder = Pick<Order, 'number' | 'currency' | 'total' | 'createdAt' | 'discount' | 'tax' | 'returnableUntil' | 'exchangedFrom'> & {
  /** Receipts that a till saved before the shop had rules have none. */
  rules?: Order['rules']
  /** A sale without a connection has neither. */
  customer?: Order['customer']
  due?: Order['due']
  table?: Order['table']
  points?: Order['points']
  /** Sales that a till saved before there were bundles have no parts, and it does not know about warranties. */
  lines: (Pick<OrderLine, 'id' | 'productName' | 'options' | 'serial' | 'quantity' | 'unit' | 'unitPrice' | 'discount' | 'orderDiscount' | 'lineTotal' | 'note'> & { parts?: OrderLine['parts']; warrantyMonths?: number })[]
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
    <article className="receipt" style={{ width: widths[texts.paper] ?? '72mm' }} aria-label={t('Receipt')}>
      <h2>{shopName()}</h2>
      <p className="lines">{texts.header}</p>
      <p>
        {order.number}, {formatTime(order.createdAt)}
        {order.exchangedFrom && <>{t(', exchange for {number}', { number: order.exchangedFrom.number })}</>}
      </p>
      {order.customer && <p>{t('Customer: {name}', { name: order.customer.name })}</p>}
      {order.table && <p>{t('Table: {name}', { name: order.table })}</p>}
      <table>
        <tbody>
          {order.lines.map((line) => (
            <tr key={line.id}>
              <td>
                {line.productName}
                {line.options && <div>{line.options}</div>}
                {line.parts && line.parts.length > 0 && <div>{describeParts(line.parts)}</div>}
                {line.note && <div>{line.note}</div>}
                {line.serial && <div>S/N {line.serial}</div>}
                {line.warrantyMonths ? <div>{t('Warranty: {months} months', { months: line.warrantyMonths })}</div> : null}
                <div>
                  {formatQuantity(line.quantity, line.unit)} × {formatPrice(line.unitPrice, line.unit)}
                </div>
                {line.discount !== '0' && <div>{t('Discount −{discount}', { discount: formatMoney(line.discount) })}</div>}
                {line.orderDiscount !== '0' && <div>{t('Part of the order discount −{orderDiscount}', { orderDiscount: formatMoney(line.orderDiscount) })}</div>}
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
              <td>{t('Saved')}</td>
              <td className="number">{money(order.discount)}</td>
            </tr>
          )}
          <tr className="total">
            <td>{t('Total')}</td>
            <td className="number">{money(order.total)}</td>
          </tr>
          {order.tax !== '0' && (
            <tr>
              <td>{t('Tax in the total')}</td>
              <td className="number">{money(order.tax)}</td>
            </tr>
          )}
          {order.payments.map((p) => (
            <tr key={p.id}>
              <td>{p.method === 'Exchange' ? t('Paid with returned goods') : (methods[p.method] ?? p.method)}</td>
              <td className="number">{money(p.cashReceived ?? p.amount)}</td>
            </tr>
          ))}
          {order.payments.map(
            (p) =>
              p.change && (
                <tr key={p.id}>
                  <td>{t('Change')}</td>
                  <td className="number">{money(p.change)}</td>
                </tr>
              ),
          )}
          {order.due && order.due !== '0' && (
            <tr>
              <td>{t('Still to pay')}</td>
              <td className="number">{money(order.due)}</td>
            </tr>
          )}
        </tfoot>
      </table>
      {order.points && (
        <p>
          {order.points.spent > 0 && <>{t('Used {points} points: −{discount}', { points: formatNumber(String(order.points.spent)), discount: money(order.points.discount) })}<br /></>}
          {t('Points: +{earned}, now {balance}', { earned: formatNumber(String(order.points.earned)), balance: formatNumber(String(order.points.balance)) })}
        </p>
      )}
      {order.returnableUntil && <p>{t('Returns until {returnableUntil}', { returnableUntil: formatTime(order.returnableUntil) })}</p>}
      <p className="lines">{texts.footer}</p>
    </article>
  )
}
