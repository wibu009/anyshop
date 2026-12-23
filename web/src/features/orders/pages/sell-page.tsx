import { useEffect, useState } from 'react'
import type { Product } from '../../catalog/types'
import type { Location, StockLevel } from '../../inventory/types'
import type { Order, Quote } from '../types'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, formatNumber } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'

interface CartLine {
  variantId: string
  quantity: string
}

interface SellBody {
  locationId: string
  lines: CartLine[]
  expectedTotal: string
}

export function SellPage() {
  const products = useLoad<Product[]>('/products')
  const locations = useLoad<Location[]>('/locations')
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const sale = useSafeSubmit<SellBody, Order>('sale', '/counter-sales')
  const [locationId, setLocationId] = useState('')
  const [cart, setCart] = useState<CartLine[]>([])
  const [quote, setQuote] = useState<Quote>()
  const [quoteError, setQuoteError] = useState<unknown>()
  const [sold, setSold] = useState<Order>()

  const variants = products.data?.flatMap((p) => p.variants.map((v) => ({ ...v, name: p.name }))) ?? []
  const onHand = (variantId: string) =>
    levels.data?.find((l) => l.variantId === variantId && l.locationId === locationId)?.onHand ?? '0'

  // The server calculates the total. A refused sale asks again, because a price may have changed.
  useEffect(() => {
    let current = true
    setQuote(undefined)
    setQuoteError(undefined)
    if (cart.length > 0 && cart.every((l) => l.quantity !== '')) {
      api.post<Quote>('/counter-sales/quote', { lines: cart }).then(
        (q) => current && setQuote(q),
        (e: unknown) => current && setQuoteError(e),
      )
    }
    return () => {
      current = false
    }
  }, [cart, sale.error])

  const done = (order: Order) => {
    setSold(order)
    setCart([])
    void levels.reload()
  }

  const editing = !sale.busy && !sale.unanswered

  return (
    <>
      <h1>Sell at the counter</h1>
      <ErrorBox error={products.error ?? locations.error ?? levels.error} />
      {sale.unanswered && (
        <UnansweredNotice what="sale" onRetry={() => void sale.retry(done)} onDiscard={sale.discard} />
      )}
      {sold && (
        <div className="success" role="status">
          Sold. Order <a href={`#/orders/${sold.id}`}>{sold.number}</a>, {formatMoney(sold.total, sold.currency)} in cash.
        </div>
      )}
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          if (!quote) return
          setSold(undefined)
          void sale.submit({ locationId, lines: cart, expectedTotal: quote.total }, done)
        }}
      >
        <fieldset disabled={!editing} style={{ border: 0, padding: 0, margin: 0 }}>
          <Field label="Location">
            <select value={locationId} onChange={(e) => setLocationId(e.target.value)} required>
              <option value="">Choose…</option>
              {locations.data?.map((l) => (
                <option key={l.id} value={l.id}>
                  {l.name}
                </option>
              ))}
            </select>
          </Field>
          {locationId && (
            <Field label="Add a product">
              <select
                value=""
                onChange={(e) => {
                  const variantId = e.target.value
                  setSold(undefined)
                  setCart((all) => [...all, { variantId, quantity: '1' }])
                }}
              >
                <option value="">Choose…</option>
                {variants
                  .filter((v) => !cart.some((l) => l.variantId === v.id))
                  .map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.name} ({v.sku}), {formatNumber(onHand(v.id))} in stock
                    </option>
                  ))}
              </select>
            </Field>
          )}
          {cart.length > 0 && (
            <div className="table">
              <table>
                <thead>
                  <tr>
                    <th>Product</th>
                    <th>Quantity</th>
                    <th className="number">Price</th>
                    <th className="number">Line total</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {cart.map((line) => {
                    const variant = variants.find((v) => v.id === line.variantId)
                    const quoted = quote?.lines.find((l) => l.variantId === line.variantId)
                    return (
                      <tr key={line.variantId}>
                        <td>{variant?.name}</td>
                        <td>
                          <input
                            aria-label={`Quantity of ${variant?.name}`}
                            value={line.quantity}
                            inputMode="numeric"
                            onChange={(e) =>
                              setCart((all) =>
                                all.map((l) => (l === line ? { ...l, quantity: e.target.value } : l)),
                              )
                            }
                          />
                        </td>
                        <td className="number">{quoted && formatMoney(quoted.unitPrice)}</td>
                        <td className="number">{quoted && formatMoney(quoted.lineTotal)}</td>
                        <td>
                          <button
                            type="button"
                            className="secondary"
                            onClick={() => setCart((all) => all.filter((l) => l !== line))}
                          >
                            Remove
                          </button>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
          <ErrorBox error={quoteError ?? sale.error} />
          <p className="total">Total: {quote ? formatMoney(quote.total, quote.currency) : '—'}</p>
          <button disabled={!quote || !locationId}>Take cash and complete sale</button>
        </fieldset>
      </form>
    </>
  )
}
