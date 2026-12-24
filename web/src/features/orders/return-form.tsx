import { useEffect, useMemo, useState } from 'react'
import { emptyCart, readCart, type Cart } from './cart'
import { CartEditor } from './cart-editor'
import { keepEnter } from './scanner'
import { isAllowed, SaleRules, useConfirmations, type ConfirmedRule } from './sale-rules'
import type { ExchangeQuote, Order, SaleLine } from './types'
import { can, useUser } from '../account/user-context'
import { useCatalog } from '../catalog/use-catalog'
import type { StockLevel } from '../inventory/types'
import { ShiftSelect, useShift } from '../payments/shift-select'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { useSafeSubmit } from '../../shared/hooks/use-safe-submit'
import type { Discount } from '../../shared/lib/discount'
import { formatMoney, formatNumber, formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { UnansweredNotice } from '../../shared/ui/unanswered-notice'

interface ReturnedLine {
  orderLineId: string
  quantity: string
  condition: string
}

interface ReturnBody {
  orderId: string
  lines: ReturnedLine[]
  cashShiftId?: string
  allowLate: boolean
  /** The shop owes the money until a refund to a bank account is approved. */
  refundLater?: boolean
}

interface ExchangeBody {
  orderId: string
  returnedLines: ReturnedLine[]
  lines: SaleLine[]
  discount?: Discount
  discountReason?: string
  expectedDifference: string
  cashShiftId?: string
  cashReceived?: string
  confirmedRules?: ConfirmedRule[]
  allowLate: boolean
}

/** Takes goods back for cash, or for other goods. */
export function ReturnForm({ order, onSaved }: { order: Order; onSaved: (message: string) => void }) {
  const user = useUser()
  const catalog = useCatalog()
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const goodsReturn = useSafeSubmit<ReturnBody, Order>(`return of order ${order.id}`, '/returns')
  const exchange = useSafeSubmit<ExchangeBody, Order>(`exchange of order ${order.id}`, '/exchanges')
  const [chosen, setChosen] = useState<ReturnedLine[]>([])
  const [isExchange, setIsExchange] = useState(false)
  const [cart, setCart] = useState<Cart>(emptyCart)
  const [isScanning, setIsScanning] = useState(false)
  const [allowLate, setAllowLate] = useState(false)
  const [cashReceived, setCashReceived] = useState('')
  const [refundLater, setRefundLater] = useState(order.online !== null)
  const [refund, setRefund] = useState<string>()
  const [quote, setQuote] = useState<ExchangeQuote>()
  const [confirmed, setConfirmed] = useConfirmations(quote?.sale.rules, !quote)
  const [quoteError, setQuoteError] = useState<unknown>()
  const content = useMemo(() => (isExchange ? readCart(cart) : undefined), [cart, isExchange])
  const lastError = goodsReturn.error ?? exchange.error
  const shift = useShift(order.locationId, lastError)

  // The server calculates what the customer gets back or has to pay.
  useEffect(() => {
    let current = true
    setRefund(undefined)
    setQuote(undefined)
    setQuoteError(undefined)
    const fail = (e: unknown) => current && setQuoteError(e)
    if (chosen.length > 0 && chosen.every((l) => l.quantity.trim())) {
      if (content) {
        const body = { orderId: order.id, returnedLines: chosen, ...content }
        api.post<ExchangeQuote>('/exchanges/quote', body).then((q) => current && setQuote(q), fail)
      } else if (!isExchange) {
        api
          .post<{ amount: string }>('/returns/quote', { orderId: order.id, lines: chosen })
          .then((q) => current && setRefund(q.amount), fail)
      }
    }
    return () => {
      current = false
    }
  }, [chosen, content, isExchange, order.id, lastError])

  const reset = () => {
    setChosen([])
    setCart(emptyCart)
    setIsExchange(false)
    setCashReceived('')
    void levels.reload()
  }
  const returned = () => {
    reset()
    onSaved(refundLater ? 'Goods are taken back. The shop owes the customer the money.' : 'Goods are taken back and the cash is refunded.')
  }
  const exchanged = (newOrder: Order) => {
    reset()
    window.location.hash = `#/orders/${newOrder.id}`
  }
  const busy = goodsReturn.busy || goodsReturn.unanswered || exchange.busy || exchange.unanswered
  const isLate = order.returnableUntil !== null && new Date(order.returnableUntil) < new Date()
  const change = (id: string, patch: Partial<ReturnedLine>) =>
    setChosen((all) => all.map((l) => (l.orderLineId === id ? { ...l, ...patch } : l)))
  const settle = () => {
    const late = { orderId: order.id, allowLate: isLate && allowLate }
    const shared = { ...late, ...(shift.id && { cashShiftId: shift.id }) }
    if (!isExchange) return goodsReturn.submit(refundLater ? { ...late, lines: chosen, refundLater } : { ...shared, lines: chosen }, returned)
    if (!content || !quote) return undefined
    return exchange.submit(
      {
        ...shared,
        returnedLines: chosen,
        ...content,
        ...(cart.discountReason && { discountReason: cart.discountReason }),
        expectedDifference: quote.difference,
        ...(cashReceived && { cashReceived }),
        ...(confirmed.length > 0 && { confirmedRules: confirmed }),
      },
      exchanged,
    )
  }
  const paysBack = quote?.difference.startsWith('-')

  return (
    <>
      {goodsReturn.unanswered && (
        <UnansweredNotice what="return" onRetry={() => void goodsReturn.retry(returned)} onDiscard={goodsReturn.discard} />
      )}
      {exchange.unanswered && (
        <UnansweredNotice what="exchange" onRetry={() => void exchange.retry(exchanged)} onDiscard={exchange.discard} />
      )}
      <form
        className="card wide"
        onKeyDown={keepEnter}
        onSubmit={(e) => {
          e.preventDefault()
          void settle()
        }}
      >
        <fieldset disabled={busy} style={{ border: 0, padding: 0, margin: 0 }}>
          {order.lines
            .filter((line) => line.returnableQuantity !== '0')
            .map((line) => {
              const row = chosen.find((l) => l.orderLineId === line.id)
              const name = [line.productName, line.options, line.serial].filter(Boolean).join(', ')
              return (
                <div className="row" key={line.id}>
                  <label>
                    <input
                      type="checkbox"
                      checked={row !== undefined}
                      onChange={(e) =>
                        setChosen((all) =>
                          e.target.checked
                            ? [...all, { orderLineId: line.id, quantity: line.returnableQuantity, condition: 'Resellable' }]
                            : all.filter((l) => l.orderLineId !== line.id),
                        )
                      }
                    />{' '}
                    Return {name}
                  </label>
                  {row && (
                    <>
                      <Field label={`How many, up to ${formatNumber(line.returnableQuantity)}`}>
                        <input
                          value={row.quantity}
                          inputMode="numeric"
                          readOnly={line.serial !== null}
                          onChange={(e) => change(line.id, { quantity: e.target.value })}
                        />
                      </Field>
                      <Field label="Condition">
                        <select value={row.condition} onChange={(e) => change(line.id, { condition: e.target.value })}>
                          <option value="Resellable">Can be sold again</option>
                          <option value="Damaged">Damaged, does not go back into stock</option>
                        </select>
                      </Field>
                    </>
                  )}
                </div>
              )
            })}
          {isLate && !can(user, 'AllowLateReturns') && (
            <p className="warning">
              Goods of this order could come back until {formatTime(order.returnableUntil!)}. Only a person whose role allows it can
              make an exception.
            </p>
          )}
          {isLate && can(user, 'AllowLateReturns') && (
            <label className="warning">
              <input type="checkbox" checked={allowLate} onChange={(e) => setAllowLate(e.target.checked)} /> Goods of this
              order could come back until {formatTime(order.returnableUntil!)}. Make an exception.
            </label>
          )}
          {chosen.length > 0 && (
            <>
              <p>
                <label>
                  <input type="checkbox" checked={isExchange} onChange={(e) => setIsExchange(e.target.checked)} /> The customer
                  takes something else instead
                </label>
              </p>
              {isExchange && (
                <CartEditor
                  cart={cart}
                  onChange={setCart}
                  onScanning={setIsScanning}
                  catalog={catalog}
                  levels={levels.data}
                  locationId={order.locationId}
                  quote={quote?.sale}
                />
              )}
              {order.online && !isExchange && (
                <p>
                  <label>
                    <input type="checkbox" checked={refundLater} onChange={(e) => setRefundLater(e.target.checked)} /> Pay the money back
                    later on this page, not in cash
                  </label>
                </p>
              )}
              {(isExchange || !refundLater) && <ShiftSelect shift={shift} />}
            </>
          )}
          <ErrorBox error={quoteError ?? catalog.error ?? lastError} />
          {refund !== undefined && <p className="total">Give back: {formatMoney(refund, order.currency)}</p>}
          {quote && (
            <>
              <SaleRules rules={quote.sale.rules} currency={quote.sale.currency} confirmed={confirmed} onConfirm={setConfirmed} />
              <p className="muted">
                Returned goods {formatMoney(quote.returned)}, new goods {formatMoney(quote.sale.total)}
              </p>
              <p className="total">
                {paysBack ? 'Give back' : 'To pay'}: {formatMoney(quote.difference.replace('-', ''), order.currency)}
              </p>
              {!paysBack && quote.difference !== '0' && (
                <Field label="Cash received (optional, shows the change)" error={fieldError(exchange.error, 'cashReceived')}>
                  <MoneyInput value={cashReceived} onChange={setCashReceived} />
                </Field>
              )}
            </>
          )}
          <button disabled={isExchange ? !quote || isScanning || !isAllowed(quote.sale.rules, confirmed) : refund === undefined}>
            {isExchange ? 'Complete exchange' : refundLater ? 'Take the goods back' : 'Take back and refund cash'}
          </button>
        </fieldset>
      </form>
    </>
  )
}
