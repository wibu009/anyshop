import { useRef, useState } from 'react'
import { addToCart, type Cart, type CartLine, type SellItem } from './cart'
import type { Quote, Scan } from './types'
import type { Piece, StockLevel } from '../inventory/types'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, formatNumber } from '../../shared/lib/format'
import { Field } from '../../shared/ui/field'

type OfferedPiece = Pick<Piece, 'serial' | 'note'>

interface SerialProps {
  line: CartLine
  name?: string
  onChange: (serial: string) => void
}

function PiecesOfServer({ locationId, ...props }: SerialProps & { locationId: string }) {
  const pieces = useLoad<Piece[]>(`/stock-units?variantId=${props.line.variantId}&inStock=true`)
  return <SerialInput {...props} pieces={pieces.data?.filter((p) => p.locationId === locationId)} />
}

/** The pieces in stock are offered, but any serial number can be typed or scanned. */
function SerialInput({ line, name, pieces, onChange }: SerialProps & { pieces?: OfferedPiece[] }) {
  const listId = `serials-${line.id}`
  return (
    <>
      <input
        aria-label={`Serial number of ${name}`}
        value={line.serial}
        list={listId}
        placeholder="Serial number"
        onChange={(e) => onChange(e.target.value)}
      />
      <datalist id={listId}>
        {pieces?.map((p) => (
          <option key={p.serial} value={p.serial}>
            {p.note}
          </option>
        ))}
      </datalist>
    </>
  )
}

/** Chooses products by scanning or from a list. A sale and an exchange both use it. */
export function CartEditor(props: {
  cart: Cart
  /** Gets a function, so an answer that arrives late never undoes what was typed in the meantime. */
  onChange: (update: (cart: Cart) => Cart) => void
  /** True while a scanned product is not in the cart yet. The sale has to wait for it. */
  onScanning: (isScanning: boolean) => void
  catalog: { items: SellItem[]; find: (variantId: string) => SellItem | undefined }
  levels?: StockLevel[]
  locationId: string
  quote?: Quote
  /** Without a connection, the till finds products and pieces by itself. */
  offline?: { scan: (code: string) => Pick<Scan, 'variantId' | 'serial'>; piecesOf: (variantId: string) => OfferedPiece[] }
}) {
  const { cart, onChange, onScanning, catalog, levels, locationId, quote, offline } = props
  const [code, setCode] = useState('')
  const [failed, setFailed] = useState<string[]>([])
  const scans = useRef({ last: Promise.resolve(), waiting: 0 })
  const onHand = (variantId: string) =>
    levels?.find((l) => l.variantId === variantId && l.locationId === locationId)?.onHand ?? '0'
  const change = (id: number, patch: Partial<CartLine>) =>
    onChange((now) => ({ ...now, lines: now.lines.map((l) => (l.id === id ? { ...l, ...patch } : l)) }))

  const look = async (scanned: string) => {
    try {
      const found = offline ? offline.scan(scanned) : await api.get<Scan>(`/counter-sales/scan?locationId=${locationId}&code=${encodeURIComponent(scanned)}`)
      const item = catalog.find(found.variantId)
      if (!item) throw new Error('This product is new. Reload the page and scan it again.')
      onChange((now) => addToCart(now, item, found.serial ?? ''))
    } catch (e) {
      setFailed((all) => [...all, `${scanned}: ${e instanceof Error ? e.message : 'Something went wrong.'}`])
    }
  }

  // The field is free again at once and scans wait for each other, because a scanner is faster than the network.
  const scan = () => {
    const scanned = code.trim()
    setCode('')
    if (!scanned) return
    const queue = scans.current
    queue.waiting++
    onScanning(true)
    queue.last = queue.last.then(async () => {
      await look(scanned)
      queue.waiting--
      onScanning(queue.waiting > 0)
    })
  }

  return (
    <>
      <div className="row">
        <Field label="Scan or type a barcode, SKU or serial number">
          <input
            value={code}
            autoComplete="off"
            onChange={(e) => setCode(e.target.value)}
            onKeyDown={(e) => {
              // A scanner ends with Enter. That must add the product, not complete the sale.
              if (e.key !== 'Enter') return
              e.preventDefault()
              scan()
            }}
          />
        </Field>
        <button type="button" className="secondary" onClick={scan}>
          Add
        </button>
        <Field label="Add a product">
          <select
            value=""
            onChange={(e) => {
              const item = catalog.find(e.target.value)
              if (item) onChange((now) => addToCart(now, item))
            }}
          >
            <option value="">Choose…</option>
            {catalog.items
              .filter((v) => v.hasSerials || !cart.lines.some((l) => l.variantId === v.id))
              .map((v) => (
                <option key={v.id} value={v.id}>
                  {v.name} ({v.sku}){levels && `, ${formatNumber(onHand(v.id))} in stock`}
                </option>
              ))}
          </select>
        </Field>
      </div>
      {failed.length > 0 && (
        <div className="error" role="alert">
          <strong>Not in the cart:</strong>
          <ul>
            {failed.map((message, index) => (
              <li key={index}>{message}</li>
            ))}
          </ul>
          <button type="button" className="secondary" onClick={() => setFailed([])}>
            OK
          </button>
        </div>
      )}
      {cart.lines.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Product</th>
                  <th>Quantity</th>
                  <th className="number">Price</th>
                  <th>Discount</th>
                  <th className="number">Line total</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {cart.lines.map((line, index) => {
                  const name = catalog.find(line.variantId)?.name
                  // The quote has the lines in the same order.
                  const quoted = quote?.lines[index]
                  return (
                    <tr key={line.id}>
                      <td>{name}</td>
                      <td>
                        {line.hasSerials ? (
                          offline ? (
                            <SerialInput line={line} name={name} pieces={offline.piecesOf(line.variantId)} onChange={(serial) => change(line.id, { serial })} />
                          ) : (
                            <PiecesOfServer line={line} name={name} locationId={locationId} onChange={(serial) => change(line.id, { serial })} />
                          )
                        ) : (
                          <input
                            aria-label={`Quantity of ${name}`}
                            value={line.quantity}
                            inputMode="numeric"
                            onChange={(e) => change(line.id, { quantity: e.target.value })}
                          />
                        )}
                      </td>
                      <td className="number">{quoted && formatMoney(quoted.unitPrice)}</td>
                      <td>
                        <input
                          aria-label={`Discount on ${name}`}
                          value={line.discount}
                          placeholder="10% or 5000"
                          onChange={(e) => change(line.id, { discount: e.target.value })}
                        />
                      </td>
                      <td className="number">{quoted && formatMoney(quoted.lineTotal)}</td>
                      <td>
                        <button
                          type="button"
                          className="secondary"
                          aria-label={`Remove ${name}`}
                          onClick={() => onChange((now) => ({ ...now, lines: now.lines.filter((l) => l.id !== line.id) }))}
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
          <div className="row">
            <Field label="Discount on everything">
              <input
                value={cart.discount}
                placeholder="10% or 5000"
                onChange={({ target }) => onChange((now) => ({ ...now, discount: target.value }))}
              />
            </Field>
            {(cart.discount || cart.lines.some((l) => l.discount)) && (
              <Field label="Reason for the discount">
                <input
                  value={cart.discountReason}
                  maxLength={200}
                  onChange={({ target }) => onChange((now) => ({ ...now, discountReason: target.value }))}
                />
              </Field>
            )}
          </div>
          {quote && (quote.discount !== '0' || quote.tax !== '0') && (
            <p className="muted">
              Before discounts {formatMoney(quote.subtotal)}, discounts {formatMoney(quote.discount)}, tax {formatMoney(quote.tax)}
            </p>
          )}
        </>
      )}
    </>
  )
}
