import { useRef, type ReactNode } from 'react'
import { CartLines, type CartProps } from './cart-editor'
import { CashAmounts } from './cash-amounts'
import { isAllowed, SaleRules, type ConfirmedRule } from './sale-rules'
import type { Quote } from './types'
import { Sign } from '../../admin/sign'
import { formatMoney } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { t } from '../../shared/i18n/t'

interface Props extends CartProps {
  quote?: Quote
  /** What the cashier confirmed for the rules of the shop. */
  confirmed: ConfirmedRule[]
  onConfirm: (all: ConfirmedRule[]) => void
  error: unknown
  cashReceived: string
  onCash: (amount: string) => void
  cashError?: string
  isReady: boolean
  /** What happened to the last sale. It stays where the eyes are, until the next product comes. */
  done?: ReactNode
  /** Something to say above the button. */
  children?: ReactNode
}

/** The right side of the counter: the cart, the total and the cash. The button always stays on the screen. */
export function SaleSlip({ quote, confirmed, onConfirm, error, cashReceived, onCash, cashError, isReady, done, children, ...cart }: Props) {
  const slip = useRef<HTMLElement>(null)
  const count = cart.cart.lines.length
  return (
    <>
    <aside ref={slip} className="slip" aria-label={t('Current sale')}>
      {done}
      {!done && cart.cart.lines.length === 0 && (
        <div className="slip-empty">
          <Sign name="scan" />
          <p>{t('Scan or tap the first product.')}</p>
        </div>
      )}
      <div className="slip-scroll">
        <CartLines {...cart} quote={quote} />
      </div>
      <ErrorBox error={error} />
      <div className="slip-pay">
        {quote && <SaleRules rules={quote.rules} currency={quote.currency} confirmed={confirmed} onConfirm={onConfirm} />}
        <p className="total">{t('Total: {part}', { part: quote ? formatMoney(quote.total, quote.currency) : '—' })}</p>
        {quote && (
          <>
            <Field label={t('Cash received (optional, shows the change)')} error={cashError}>
              <MoneyInput value={cashReceived} onChange={onCash} />
            </Field>
            <CashAmounts total={quote.total} value={cashReceived} onChoose={onCash} />
          </>
        )}
        {children}
        <button className="pay" disabled={!isReady || (quote && !isAllowed(quote.rules, confirmed))}>
          {t('Take cash and complete sale')}
        </button>
      </div>
    </aside>
      {/* On a small screen, the cart is below the products. */}
      {count > 0 && (
        <button type="button" className="to-slip" onClick={() => slip.current?.scrollIntoView({ behavior: 'smooth' })}>
          <span>
            {count} {count === 1 ? t('product') : t('products')}
          </span>
          <strong>{quote ? formatMoney(quote.total, quote.currency) : '…'}</strong>
          <span>{t('To the cart')}</span>
        </button>
      )}
    </>
  )
}
