import { useEffect, useMemo, useState } from 'react'
import { addToCart, emptyCart, readCart, type Cart } from '../cart'
import { CartEditor } from '../cart-editor'
import { ProductTiles } from '../product-tiles'
import type { Order, Quote, SaleLine } from '../types'
import { useCatalog } from '../../catalog/use-catalog'
import { LocationSelect } from '../../inventory/location-select'
import type { Location, StockLevel } from '../../inventory/types'
import { ShiftSelect, useShift } from '../../payments/shift-select'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import type { Discount } from '../../../shared/lib/discount'
import { formatMoney, formatNumber } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'

interface SellBody {
  locationId: string
  lines: SaleLine[]
  discount?: Discount
  discountReason?: string
  expectedTotal: string
  cashShiftId?: string
  cashReceived?: string
}

function SoldNotice({ order }: { order: Order }) {
  const change = order.payments.find((p) => p.change && p.change !== '0')?.change
  return (
    <div className="success" role="status">
      Sold. Order <a href={`#/orders/${order.id}`}>{order.number}</a>, {formatMoney(order.total, order.currency)} in cash.
      {change && <strong> Give {formatMoney(change, order.currency)} back.</strong>}{' '}
      <a href={`#/receipt/${order.id}`}>Print the receipt</a>
    </div>
  )
}

export function SellPage() {
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const sale = useSafeSubmit<SellBody, Order>('sale', '/counter-sales')
  const [locationId, setLocationId] = useState('')
  const shift = useShift(locationId, sale.error)
  const [cart, setCart] = useState<Cart>(emptyCart)
  const [isScanning, setIsScanning] = useState(false)
  const [cashReceived, setCashReceived] = useState('')
  const [quote, setQuote] = useState<Quote>()
  const [quoteError, setQuoteError] = useState<unknown>()
  const [sold, setSold] = useState<Order>()
  const content = useMemo(() => readCart(cart), [cart])

  // The server calculates the total. A refused sale asks again, because a price may have changed.
  useEffect(() => {
    let current = true
    setQuote(undefined)
    setQuoteError(undefined)
    if (content && locationId) {
      api.post<Quote>('/counter-sales/quote', { locationId, ...content }).then(
        (q) => current && setQuote(q),
        (e: unknown) => current && setQuoteError(e),
      )
    }
    return () => {
      current = false
    }
  }, [content, locationId, sale.error])

  const done = (order: Order) => {
    setSold(order)
    setCart(emptyCart)
    setCashReceived('')
    void levels.reload()
  }

  return (
    <>
      <h1>Sell at the counter</h1>
      <ErrorBox error={catalog.error ?? locations.error ?? levels.error} />
      {sale.unanswered && <UnansweredNotice what="sale" onRetry={() => void sale.retry(done)} onDiscard={sale.discard} />}
      {sold && <SoldNotice order={sold} />}
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (!quote || !content) return
          setSold(undefined)
          void sale.submit(
            {
              locationId,
              ...content,
              ...(cart.discountReason && { discountReason: cart.discountReason }),
              expectedTotal: quote.total,
              ...(shift.id && { cashShiftId: shift.id }),
              ...(cashReceived && { cashReceived }),
            },
            done,
          )
        }}
      >
        <fieldset className="counter" disabled={sale.busy || sale.unanswered} style={{ border: 0, padding: 0, margin: 0 }}>
          <div className="card wide">
          <LocationSelect
            locations={locations.data}
            value={locationId}
            onChange={setLocationId}
          />
          {locationId && (
            <>
              <ShiftSelect shift={shift} />
              <CartEditor
                cart={cart}
                onChange={(update) => {
                  setSold(undefined)
                  setCart(update)
                }}
                onScanning={setIsScanning}
                catalog={catalog}
                levels={levels.data}
                locationId={locationId}
                quote={quote}
              />
              <ProductTiles
                items={catalog.items}
                onChoose={(item) => {
                  setSold(undefined)
                  setCart((now) => addToCart(now, item))
                }}
              />
            </>
          )}
          </div>
          <aside className="slip">
          <ul className="slip-lines">
            {quote?.lines.map((line, i) => (
              <li key={i}>
                <span>
                  {formatNumber(line.quantity)} × {catalog.find(line.variantId)?.name}
                </span>
                <span>{formatMoney(line.lineTotal)}</span>
              </li>
            ))}
          </ul>
          <ErrorBox error={quoteError ?? sale.error} />
          <p className="total">Total: {quote ? formatMoney(quote.total, quote.currency) : '—'}</p>
          {quote && (
            <Field label="Cash received (optional, shows the change)" error={fieldError(sale.error, 'cashReceived')}>
              <MoneyInput value={cashReceived} onChange={setCashReceived} />
            </Field>
          )}
          <button disabled={!quote || !locationId || isScanning}>Take cash and complete sale</button>
          </aside>
        </fieldset>
      </form>
    </>
  )
}
