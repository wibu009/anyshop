import { formatQuantity, readQuantity, writeQuantity } from '../../shared/lib/units'
import { useEffect, useMemo, useState } from 'react'
import { emptyCart, readCart, type Cart } from './cart'
import { CartEditor } from './cart-editor'
import { keepEnter } from './scanner'
import { isAllowed, SaleRules, useConfirmations, type ConfirmedRule } from './sale-rules'
import type { ExchangeQuote, Order, SaleLine } from './types'
import { can, useUser } from '../account/user-context'
import { useCatalog } from '../catalog/use-catalog'
import type { Location, StockLevel } from '../inventory/types'
import { CounterPayment, hasCardCode, useCounterPayment, type PaymentPart } from '../payments/counter-payment'
import { ShiftSelect, useShift } from '../payments/shift-select'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { useSafeSubmit } from '../../shared/hooks/use-safe-submit'
import { addAmounts } from '../../shared/lib/amounts'
import type { Discount } from '../../shared/lib/discount'
import { formatMoney, formatNumber, formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { UnansweredNotice } from '../../shared/ui/unanswered-notice'
import { t } from '../../shared/i18n/t'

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
  locationId?: string
  /** The shop owes the money until a refund to a bank account is approved. */
  refundLater?: boolean
  /** What the page shows. The server refuses the return if it is another amount by now. */
  expectedRefund?: string
}

interface ExchangeBody extends PaymentPart {
  orderId: string
  returnedLines: ReturnedLine[]
  lines: SaleLine[]
  discount?: Discount
  discountReason?: string
  expectedDifference: string
  cashShiftId?: string
  confirmedRules?: ConfirmedRule[]
  allowLate: boolean
  locationId?: string
}

/** What goes back to a gift card, because it paid (rule 6.6). */
interface CardShare {
  lastFour: string
  amount: string
}

/** Takes goods back for cash, or for other goods. */
export function ReturnForm({ order, onSaved }: { order: Order; onSaved: (message: string) => void }) {
  const user = useUser()
  // Money usually goes back the way it came.
  const isTransferred = order.payments.some((p) => p.method === 'BankTransfer')
  const catalog = useCatalog()
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const open = useLoad<Location[]>('/locations').data?.filter((l) => !l.isClosed)
  const [chosenPlace, setPlace] = useState('')
  // Usually where the goods were sold, unless that shop is closed by now.
  const locationId = chosenPlace || (!open || open.some((l) => l.id === order.locationId) ? order.locationId : (open[0]?.id ?? order.locationId))
  const place = locationId === order.locationId ? {} : { locationId }
  const goodsReturn = useSafeSubmit<ReturnBody, Order>(`return of order ${order.id}`, '/returns')
  const exchange = useSafeSubmit<ExchangeBody, Order>(`exchange of order ${order.id}`, '/exchanges', { isPersonal: hasCardCode })
  const [chosen, setChosen] = useState<ReturnedLine[]>([])
  const [isExchange, setIsExchange] = useState(false)
  const [cart, setCart] = useState<Cart>(emptyCart)
  const [isScanning, setIsScanning] = useState(false)
  const [allowLate, setAllowLate] = useState(false)
  const [refundLater, setRefundLater] = useState(order.online !== null || isTransferred)
  const [refund, setRefund] = useState<string>()
  const [lessDue, setLessDue] = useState('0')
  const [toCards, setToCards] = useState<CardShare[]>([])
  const [byMarketplace, setByMarketplace] = useState(false)
  const [quote, setQuote] = useState<ExchangeQuote>()
  const pays = quote !== undefined && !quote.difference.startsWith('-') && quote.difference !== '0'
  const payment = useCounterPayment(pays ? quote.difference : undefined, true)
  const [confirmed, setConfirmed] = useConfirmations(quote?.sale.rules, !quote)
  const [quoteError, setQuoteError] = useState<unknown>()
  const content = useMemo(() => (isExchange ? readCart(cart) : undefined), [cart, isExchange])
  const lastError = goodsReturn.error ?? exchange.error
  const returnedLines = useMemo(() => chosen.map((l) => ({ ...l, quantity: readQuantity(l.quantity) })), [chosen])
  const shift = useShift(locationId, lastError)

  // The server calculates what the customer gets back or has to pay.
  useEffect(() => {
    let current = true
    setRefund(undefined)
    setQuote(undefined)
    setQuoteError(undefined)
    const fail = (e: unknown) => current && setQuoteError(e)
    if (chosen.length > 0 && chosen.every((l) => l.quantity.trim())) {
      if (content) {
        const body = { orderId: order.id, returnedLines, ...content, locationId }
        api.post<ExchangeQuote & { toGiftCards: CardShare[] }>('/exchanges/quote', body).then((q) => {
          if (!current) return
          setQuote(q)
          setToCards(q.toGiftCards)
        }, fail)
      } else if (!isExchange) {
        api
          .post<{ amount: string; lessDue: string; toGiftCards: CardShare[]; byMarketplace: boolean }>('/returns/quote', { orderId: order.id, lines: returnedLines })
          .then((q) => {
            if (!current) return
            setRefund(q.amount)
            setLessDue(q.lessDue)
            setToCards(q.toGiftCards)
            setByMarketplace(q.byMarketplace)
          }, fail)
      }
    }
    return () => {
      current = false
    }
  }, [chosen, returnedLines, content, isExchange, order.id, locationId, lastError])

  const reset = () => {
    setChosen([])
    setCart(emptyCart)
    setIsExchange(false)
    payment.reset()
    void levels.reload()
  }
  const paysBack = quote?.difference.startsWith('-')
  // Everything goes back to gift cards, so nobody hands out money.
  const isOnlyCards = !isExchange && refund !== undefined && Number(refund) > 0 && toCards.length > 0 && addAmounts(toCards.map((c) => c.amount)) === refund
  // The goods only make the debt smaller, so no money moves.
  const isOnlyDebt = !isExchange && refund === '0' && lessDue !== '0'
  // The marketplace pays the customer back, and the shop gets less from it.
  const isPaidThere = !isExchange && byMarketplace
  const returned = (saved: Order) => {
    reset()
    const points = saved.points ? ` ${t('The points of the customer changed too: they have {balance} now.', { balance: formatNumber(String(saved.points.balance)) })}` : ''
    onSaved((isPaidThere ? t('Goods are taken back. The marketplace pays the customer back.') : isOnlyDebt ? t('Goods are taken back. The customer has to pay less now.') : isOnlyCards ? t('Goods are taken back, and the money is on the gift card again.') : refundLater ? t('Goods are taken back. The shop owes the customer the money.') : t('Goods are taken back and the cash is refunded.')) + points)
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
    const late = { orderId: order.id, allowLate: isLate && allowLate, ...place }
    const shared = { ...late, ...(shift.id && { cashShiftId: shift.id }) }
    if (!isExchange) return goodsReturn.submit({ ...(refundLater ? { ...late, refundLater } : shared), lines: returnedLines, expectedRefund: refund }, returned)
    if (!content || !quote) return undefined
    return exchange.submit(
      {
        ...shared,
        returnedLines,
        ...content,
        ...(cart.discountReason && { discountReason: cart.discountReason }),
        expectedDifference: quote.difference,
        ...(pays && payment.body),
        ...(confirmed.length > 0 && { confirmedRules: confirmed }),
      },
      exchanged,
    )
  }

  return (
    <>
      {goodsReturn.unanswered && (
        <UnansweredNotice what={t('return')} onRetry={() => void goodsReturn.retry(returned)} onDiscard={goodsReturn.discard} />
      )}
      {exchange.unanswered && (
        <UnansweredNotice what={t('exchange')} onRetry={() => void exchange.retry(exchanged)} onDiscard={exchange.discard} />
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
                            ? [...all, { orderLineId: line.id, quantity: writeQuantity(line.returnableQuantity), condition: 'Resellable' }]
                            : all.filter((l) => l.orderLineId !== line.id),
                        )
                      }
                    />{' '}{t('Return {name}', { name })}
                  </label>
                  {row && (
                    <>
                      <Field label={t('How many, up to {returnableQuantity}', { returnableQuantity: formatQuantity(line.returnableQuantity, line.unit) })}>
                        <input
                          value={row.quantity}
                          inputMode="decimal"
                          readOnly={line.serial !== null}
                          onChange={(e) => change(line.id, { quantity: e.target.value })}
                        />
                      </Field>
                      {catalog.find(line.variantId)?.hasStock === false && line.parts.length === 0 ? <p className="muted">{t('Nobody sells it a second time, and its ingredients are gone.')}</p> : <Field label={t('Condition')}>
                        <select value={row.condition} onChange={(e) => change(line.id, { condition: e.target.value })}>
                          <option value="Resellable">{t('Can be sold again')}</option>
                          <option value="Damaged">{t('Damaged, does not go back into stock')}</option>
                        </select>
                      </Field>}
                    </>
                  )}
                </div>
              )
            })}
          {isLate && !can(user, 'AllowLateReturns') && (
            <p className="warning">
              {t('Goods of this order could come back until {returnableUntil}. Only a person whose role allows it can make an exception.', { returnableUntil: formatTime(order.returnableUntil!) })}
            </p>
          )}
          {isLate && can(user, 'AllowLateReturns') && (
            <label className="warning">
              <input type="checkbox" checked={allowLate} onChange={(e) => setAllowLate(e.target.checked)} />{' '}{t('Goods of this order could come back until {returnableUntil}. Make an exception.', { returnableUntil: formatTime(order.returnableUntil!) })}
            </label>
          )}
          {chosen.length > 0 && (
            <>
              {open && open.length > 1 && (
                <Field label={t('The goods are here')}>
                  <select value={locationId} onChange={(e) => setPlace(e.target.value)}>
                    {open.map((l) => (
                      <option key={l.id} value={l.id}>
                        {l.name}
                      </option>
                    ))}
                  </select>
                </Field>
              )}
              {order.due === '0' && (
              <p>
                <label>
                  <input type="checkbox" checked={isExchange} onChange={(e) => setIsExchange(e.target.checked)} />{' '}{t('The customer takes something else instead')}
                </label>
              </p>
              )}
              {isExchange && (
                <CartEditor
                  cart={cart}
                  onChange={setCart}
                  onScanning={setIsScanning}
                  catalog={catalog}
                  levels={levels.data}
                  locationId={locationId}
                  quote={quote?.sale}
                />
              )}
              {(order.online || isTransferred) && !isExchange && !isPaidThere && (
                <p>
                  <label>
                    <input type="checkbox" checked={refundLater} onChange={(e) => setRefundLater(e.target.checked)} />{' '}{t('Pay the money back later on this page, not in cash')}
                  </label>
                </p>
              )}
              {(isExchange || !refundLater) && !isOnlyDebt && !isOnlyCards && !isPaidThere && <ShiftSelect shift={shift} />}
            </>
          )}
          <ErrorBox error={quoteError ?? catalog.error ?? lastError} />
          {refund !== undefined && lessDue !== '0' && <p>{t('The customer has to pay {lessDue} less for this order.', { lessDue: formatMoney(lessDue, order.currency) })}</p>}
          {refund !== undefined && isPaidThere && <p>{t('The marketplace pays {refund} back to the customer and takes it off from what it owes the shop.', { refund: formatMoney(refund, order.currency) })}</p>}
          {refund !== undefined && !isOnlyDebt && !isPaidThere && <p className="total">{t('Give back: {refund}', { refund: formatMoney(refund, order.currency) })}</p>}
          {(refund !== undefined || paysBack) && toCards.map((c) => (
            <p key={c.lastFour} className="warning">
              {t('{amount} of it goes back to the gift card …{lastFour}, and not to the customer in cash.', { amount: formatMoney(c.amount, order.currency), lastFour: c.lastFour })}
            </p>
          ))}
          {quote && (
            <>
              <SaleRules rules={quote.sale.rules} currency={quote.sale.currency} confirmed={confirmed} onConfirm={setConfirmed} />
              <p className="muted">
                {t('Returned goods {returned}, new goods {total}', { returned: formatMoney(quote.returned), total: formatMoney(quote.sale.total) })}
              </p>
              <p className="total">
                {paysBack ? t('Give back') : t('To pay')}: {formatMoney(quote.difference.replace('-', ''), order.currency)}
              </p>
              {pays && <CounterPayment payment={payment} currency={order.currency} error={exchange.error} />}
            </>
          )}
          <button disabled={isExchange ? !quote || isScanning || (pays && !payment.isReady) || !isAllowed(quote.sale.rules, confirmed) : refund === undefined}>
            {isExchange ? t('Complete exchange') : refundLater || isOnlyDebt || isOnlyCards || isPaidThere ? t('Take the goods back') : t('Take back and refund cash')}
          </button>
        </fieldset>
      </form>
    </>
  )
}
