import { isGiftCode } from '../payments/gift-codes'
import { useEffect, useRef, useState } from 'react'
import { Sign } from '../../admin/sign'
import { addToCart, type Cart, type CartLine, type SellItem } from './cart'
import { useScanner } from './scanner'
import type { Quote, Scan } from './types'
import { pictureUrl } from '../design/pictures'
import type { Piece, StockLevel } from '../inventory/types'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { describeExtras } from '../../shared/lib/extras'
import { formatMoney } from '../../shared/lib/format'
import { formatPrice, formatQuantity, isDivided, roundQuantity } from '../../shared/lib/units'
import { ExtrasFields } from '../../shared/ui/extras-fields'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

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
        aria-label={t('Serial number of {name}', { name })}
        value={line.serial}
        list={listId}
        placeholder={t('Serial number')}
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

export interface CartProps {
  cart: Cart
  /** Gets a function, so an answer that arrives late never undoes what was typed in the meantime. */
  onChange: (update: (cart: Cart) => Cart) => void
  catalog: { items: SellItem[]; find: (variantId: string) => SellItem | undefined; reload?: () => Promise<void> }
  locationId: string
  /** Without a connection, the till finds products and pieces by itself. */
  offline?: { scan: (code: string) => Pick<Scan, 'variantId' | 'serial' | 'quantity'>; piecesOf: (variantId: string) => OfferedPiece[] }
}

interface PickerProps extends CartProps {
  /** True while a scanned product is not in the cart yet. The sale has to wait for it. */
  onScanning: (isScanning: boolean) => void
  levels?: StockLevel[]
}

/** Puts products into the cart by scanning or from a list. */
export function CartPicker({ cart, onChange, onScanning, catalog, levels, locationId, offline }: PickerProps) {
  const [code, setCode] = useState('')
  const [failed, setFailed] = useState<string[]>([])
  const scans = useRef({ last: Promise.resolve(), waiting: 0 })
  const onHand = (variantId: string) => {
    const level = levels?.find((l) => l.variantId === variantId && l.locationId === locationId)
    return level ? String(roundQuantity(Number(level.onHand) - Number(level.expired))) : '0'
  }

  // A scan waits for the network, and the list of products may arrive in the meantime.
  const newest = useRef(catalog)
  useEffect(() => {
    newest.current = catalog
  }, [catalog])
  const findItem = async (variantId: string) => {
    if (!newest.current.find(variantId)) {
      // The page has just opened, or somebody added the product a moment ago.
      await newest.current.reload?.()
      // The page gets the new list a moment after it has arrived.
      for (let i = 0; i < 20 && !newest.current.find(variantId); i++) await new Promise((resolve) => setTimeout(resolve, 25))
    }
    return newest.current.find(variantId)
  }

  const look = async (scanned: string) => {
    if (isGiftCode(scanned)) {
      // Its code is worth money, so it goes into no address and stays on no screen.
      setFailed((all) => [...all, t('This was a gift card. Tap “Pay with a gift card” and scan it there.')])
      return
    }
    try {
      const found = offline ? offline.scan(scanned) : await api.get<Scan>(`/counter-sales/scan?locationId=${locationId}&code=${encodeURIComponent(scanned)}`)
      const item = await findItem(found.variantId)
      if (!item) throw new Error(t('This product is new. Reload the page and scan it again.'))
      onChange((now) => addToCart(now, item, found.serial ?? '', found.quantity ?? ''))
    } catch (e) {
      setFailed((all) => [...all, `${scanned}: ${e instanceof Error ? e.message : t('Something went wrong.')}`])
    }
  }

  // The field is free again at once and scans wait for each other, because a scanner is faster than the network.
  const scan = (text: string) => {
    const scanned = text.trim()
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

  useScanner(scan)

  return (
    <>
      <div className="scan">
        <Field label={t('Scan or type a barcode, SKU or serial number')}>
          <input
            value={code}
            autoComplete="off"
            onChange={(e) => setCode(e.target.value)}
            onKeyDown={(e) => {
              // A scanner ends with Enter. That must add the product, not complete the sale.
              if (e.key !== 'Enter') return
              e.preventDefault()
              scan(code)
              setCode('')
            }}
          />
        </Field>
        <button type="button" className="secondary" onClick={() => (scan(code), setCode(''))}>
          {t('Add')}
        </button>
        <Field label={t('Add a product')}>
          <select
            value=""
            onChange={(e) => {
              const item = catalog.find(e.target.value)
              if (item) onChange((now) => addToCart(now, item))
            }}
          >
            <option value="">{t('Choose…')}</option>
            {catalog.items
              .filter((v) => !v.isIngredient)
              .filter((v) => v.hasSerials || isDivided(v.unit) || v.extras.length > 0 || !cart.lines.some((l) => l.variantId === v.id))
              .map((v) => (
                <option key={v.id} value={v.id}>
                  {v.name} ({v.sku}){levels && v.hasStock && t(', {id} in stock', { id: formatQuantity(onHand(v.id), v.unit) })}
                </option>
              ))}
          </select>
        </Field>
      </div>
      {failed.length > 0 && (
        <div className="error" role="alert">
          <strong>{t('Not in the cart:')}</strong>
          <ul>
            {failed.map((message, index) => (
              <li key={index}>{message}</li>
            ))}
          </ul>
          <button type="button" className="secondary" onClick={() => setFailed([])}>
            {t('OK')}
          </button>
        </div>
      )}
    </>
  )
}

/** What is made for a customer can be made the way they like it. */
export const takesNote = (item: SellItem) => item.extras.length > 0 || (!item.hasStock && !item.isBundle)

const step = (quantity: string, by: number) => String(Math.max(1, Number(quantity) + by))

/** What is in the cart, with everything that can be changed about it. */
export function CartLines({ cart, onChange, catalog, locationId, quote, offline, hasDiscounts = true }: CartProps & { quote?: Quote; hasDiscounts?: boolean }) {
  const change = (id: number, patch: Partial<CartLine>) =>
    onChange((now) => ({ ...now, lines: now.lines.map((l) => (l.id === id ? { ...l, ...patch } : l)) }))
  // Only the newest line shows everything that can be chosen, or the one that somebody opens. The cart is small.
  const newest = cart.lines.at(-1)?.id
  const [opened, setOpened] = useState(newest)
  const list = useRef<HTMLUListElement>(null)
  useEffect(() => setOpened(newest), [newest])
  useEffect(() => {
    // Only inside the slip. On a phone, the page must not jump away from the products.
    const [slip, last] = [list.current?.closest('.slip-scroll'), list.current?.lastElementChild]
    if (slip && last) slip.scrollTop += last.getBoundingClientRect().top - slip.getBoundingClientRect().top
    // The payment needs more room as soon as the prices are there.
  }, [newest, quote?.lines.length])
  if (cart.lines.length === 0) return null
  return (
    <>
      <ul ref={list} className="cart-lines" aria-label={t('Cart')}>
        {cart.lines.map((line, index) => {
          const item = catalog.find(line.variantId)
          // Two teas need two names, or nobody who listens to the page knows which one a button belongs to.
          const isAlone = cart.lines.filter((l) => l.variantId === line.variantId).length === 1 || line.hasSerials
          const name = item && (isAlone ? item.name : `${item.name}, ${index + 1}`)
          const image = item?.product.imageIds[0]
          // The quote has the lines in the same order.
          const quoted = quote?.lines[index]
          // Half a kilogram is typed. The buttons only know whole pieces.
          const isWhole = /^\d{1,6}$/.test(line.quantity)
          return (
            <li key={line.id}>
              {image ? <img src={pictureUrl(image)} alt="" /> : <span className="letters" aria-hidden="true">{item?.product.name.slice(0, 2)}</span>}
              <div className="cart-name">
                <strong>{item?.name}</strong>
                {quoted && <small className="muted">{formatPrice(quoted.unitPrice, item?.unit)}</small>}
              </div>
              <span className="cart-amount">{quoted ? formatMoney(quoted.lineTotal) : '…'}</span>
              <button
                type="button"
                className="plain cart-remove"
                aria-label={t('Remove {name}', { name })}
                onClick={() => onChange((now) => ({ ...now, lines: now.lines.filter((l) => l.id !== line.id) }))}
              >
                <Sign name="close" />
              </button>
              <div className="cart-tools">
                {line.hasSerials ? (
                  offline ? (
                    <SerialInput line={line} name={name} pieces={offline.piecesOf(line.variantId)} onChange={(serial) => change(line.id, { serial })} />
                  ) : (
                    <PiecesOfServer line={line} name={name} locationId={locationId} onChange={(serial) => change(line.id, { serial })} />
                  )
                ) : (
                  <span className="stepper">
                    <button type="button" className="plain" aria-label={t('One less of {name}', { name })} disabled={!isWhole || Number(line.quantity) <= 1} onClick={() => change(line.id, { quantity: step(line.quantity, -1) })}>
                      <Sign name="minus" />
                    </button>
                    <input
                      aria-label={t('Quantity of {name}', { name })}
                      data-quantity=""
                      value={line.quantity}
                      inputMode="decimal"
                      // Only a new line of something that is weighed has none.
                      autoFocus={line.quantity === ''}
                      placeholder={isDivided(item?.unit) ? formatQuantity('0', item?.unit) : undefined}
                      onChange={(e) => change(line.id, { quantity: e.target.value })}
                    />
                    <button type="button" className="plain" aria-label={t('One more of {name}', { name })} disabled={!isWhole} onClick={() => change(line.id, { quantity: step(line.quantity, 1) })}>
                      <Sign name="plus" />
                    </button>
                  </span>
                )}
                {hasDiscounts && <input
                  className="cart-discount"
                  aria-label={t('Discount on {name}', { name })}
                  value={line.discount}
                  placeholder={t('Discount')}
                  onChange={(e) => change(line.id, { discount: e.target.value })}
                />}
              </div>
              {item && takesNote(item) && (
                <div className="cart-extras" hidden={opened !== line.id}>
                  <ExtrasFields groups={item.extras} chosen={line.extras} onChange={(extras) => change(line.id, { extras })} note={{ value: line.note ?? '', onChange: (note) => change(line.id, { note }) }} name={name} />
                </div>
              )}
              {item && takesNote(item) && opened !== line.id && (
                <button type="button" className="plain cart-chosen" aria-label={t('Change what was chosen for {name}', { name })} onClick={(e) => {
                  const row = e.currentTarget.closest('li')
                  setOpened(line.id)
                  // The button is gone then, so somebody at the keyboard goes on at the first choice.
                  requestAnimationFrame(() => row?.querySelector<HTMLElement>('.cart-extras input')?.focus())
                }}>
                  {[describeExtras(item.extras, line.extras), line.note?.trim() && `“${line.note.trim()}”`].filter(Boolean).join(', ') || t('Extras')}
                </button>
              )}
            </li>
          )
        })}
      </ul>
      {hasDiscounts && <SaleDiscount cart={cart} onChange={onChange} quote={quote} />}
    </>
  )
}

/** The discount on the whole sale, and what it does. */
export function SaleDiscount({ cart, onChange, quote }: Pick<CartProps, 'cart' | 'onChange'> & { quote?: Quote }) {
  return (
    <>
      <div className="cart-all">
        <Field label={t('Discount on everything')}>
          <input
            value={cart.discount}
            placeholder={t('10% or 5000')}
            onChange={({ target }) => onChange((now) => ({ ...now, discount: target.value }))}
          />
        </Field>
        {(cart.discount || cart.lines.some((l) => l.discount)) && (
          <Field label={t('Reason for the discount')}>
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
          {t('Before discounts {subtotal}, discounts {discount}, tax {tax}', { subtotal: formatMoney(quote.subtotal), discount: formatMoney(quote.discount), tax: formatMoney(quote.tax) })}
        </p>
      )}
    </>
  )
}

/** Both parts below each other, for an exchange. */
export function CartEditor({ onScanning, levels, quote, ...cart }: PickerProps & { quote?: Quote }) {
  return (
    <>
      <CartPicker {...cart} onScanning={onScanning} levels={levels} />
      <CartLines {...cart} quote={quote} />
    </>
  )
}
