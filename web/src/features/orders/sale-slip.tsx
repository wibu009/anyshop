import type { ReactNode } from 'react'
import { CartLines, type CartProps } from './cart-editor'
import { CashAmounts } from './cash-amounts'
import type { Quote } from './types'
import { Sign } from '../../admin/sign'
import { formatMoney } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'

interface Props extends CartProps {
  quote?: Quote
  error: unknown
  cashReceived: string
  onCash: (amount: string) => void
  cashError?: string
  isReady: boolean
  /** Something to say above the button. */
  children?: ReactNode
}

/** The right side of the counter: the cart, the total and the cash. The button always stays on the screen. */
export function SaleSlip({ quote, error, cashReceived, onCash, cashError, isReady, children, ...cart }: Props) {
  return (
    <aside className="slip" aria-label="Current sale">
      {cart.cart.lines.length === 0 && (
        <div className="slip-empty">
          <Sign name="scan" />
          <p>Scan or tap the first product.</p>
        </div>
      )}
      <div className="slip-scroll">
        <CartLines {...cart} quote={quote} />
      </div>
      <ErrorBox error={error} />
      <div className="slip-pay">
        <p className="total">Total: {quote ? formatMoney(quote.total, quote.currency) : '—'}</p>
        {quote && (
          <>
            <Field label="Cash received (optional, shows the change)" error={cashError}>
              <MoneyInput value={cashReceived} onChange={onCash} />
            </Field>
            <CashAmounts total={quote.total} value={cashReceived} onChoose={onCash} />
          </>
        )}
        {children}
        <button className="pay" disabled={!isReady}>
          Take cash and complete sale
        </button>
      </div>
    </aside>
  )
}
