import { useRef, type ReactNode } from 'react'
import { CartLines, SaleDiscount, type CartProps } from './cart-editor'
import { isAllowed, SaleRules, type ConfirmedRule } from './sale-rules'
import type { Quote } from './types'
import { CounterPayment, takeText, type CounterPaymentState, type TransferAccount } from '../payments/counter-payment'
import { Sign } from '../../admin/sign'
import { formatMoney, formatNumber } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

interface Props extends CartProps {
  quote?: Quote
  /** What the cashier confirmed for the rules of the shop. */
  confirmed: ConfirmedRule[]
  onConfirm: (all: ConfirmedRule[]) => void
  error: unknown
  payment: CounterPaymentState
  /** What the server refused about the money. */
  refusal?: unknown
  account?: TransferAccount | null | 'unknown'
  isReady: boolean
  /** What happened to the last sale. It stays where the eyes are, until the next product comes. */
  done?: ReactNode
  /** Asks who buys. */
  buyer?: ReactNode
  /** Asks for a code of the customer. A till without a connection knows none. */
  code?: ReactNode
  /** Nothing has to be paid now. */
  isPaidLater?: boolean
  /** The points that the customer gets for it. */
  earns?: number
  /** What a table ordered before. It is paid now, or gets more. */
  tab?: ReactNode
  /** The table that pays now. */
  payingTable?: string
  /** The button that writes something down for a table. Nobody pays then. */
  writeDown?: ReactNode
  /** Something to say above the button. */
  children?: ReactNode
}

/** The right side of the counter: the cart, the total and the payment. The button always stays on the screen. */
export function SaleSlip({ quote, confirmed, onConfirm, error, payment, refusal, account, isReady, done, buyer, code, isPaidLater, earns, tab, payingTable, writeDown, children, ...cart }: Props) {
  const slip = useRef<HTMLElement>(null)
  const count = cart.cart.lines.length
  return (
    <>
    <aside ref={slip} className="slip" aria-label={t('Current sale')}>
      {done}
      {!done && !tab && cart.cart.lines.length === 0 && (
        <div className="slip-empty">
          <Sign name="scan" />
          <p>{t('Scan or tap the first product.')}</p>
        </div>
      )}
      <div className="slip-scroll">
        {tab}
        {/* A table gets its discount when it pays. */}
        <CartLines {...cart} quote={quote} hasDiscounts={!writeDown} />
        {payingTable && <SaleDiscount {...cart} quote={quote} />}
      </div>
      <ErrorBox error={error} />
      <div className="slip-pay">
        {quote && <SaleRules rules={quote.rules} currency={quote.currency} confirmed={confirmed} onConfirm={onConfirm} />}
        <p className="total">{t('Total: {part}', { part: quote ? formatMoney(quote.total, quote.currency) : '—' })}</p>
        {(count > 0 || payingTable) && !writeDown && code}
        {(count > 0 || payingTable) && !writeDown && buyer}
        {earns ? <p className="muted">{t('Earns {points} points.', { points: formatNumber(String(earns)) })}</p> : null}
        {quote && !writeDown && !isPaidLater && <CounterPayment payment={payment} currency={quote.currency} error={refusal} account={account} />}
        {children}
        {writeDown ?? <button className="pay" disabled={!isReady || !payment.isReady || (quote && !isAllowed(quote.rules, confirmed))}>
          {isPaidLater ? t('Complete sale, paid later') : takeText(payment, t('Take cash and complete sale'), t('The money arrived, complete sale'), t('Everything is paid, complete sale'))}
        </button>}
      </div>
    </aside>
      {/* On a small screen, the cart is below the products. */}
      {(count > 0 || payingTable) && (
        <button type="button" className="to-slip" onClick={() => slip.current?.scrollIntoView({ behavior: 'smooth' })}>
          <span>
            {count === 0 ? payingTable : <>{count} {count === 1 ? t('product') : t('products')}</>}
          </span>
          <strong>{quote ? formatMoney(quote.total, quote.currency) : '…'}</strong>
          <span>{t('To the cart')}</span>
        </button>
      )}
    </>
  )
}
