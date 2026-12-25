import { roundQuantity, type Unit } from '../shared/lib/units'
import { useSyncExternalStore } from 'react'
import { lineKey } from '../shared/lib/extras'
import { local, readStored, store } from '../shared/lib/storage'

export interface CartItem {
  variantId: string
  slug: string
  name: string
  /** With the names of the extras. */
  options: string
  imageId: string | null
  quantity: number
  /** Missing in carts from before there were units. */
  unit?: Unit
  extras?: string[]
  note?: string
}

const cartKey = 'anyshop.cart'
const listeners = new Set<() => void>()

function read(): CartItem[] {
  const stored = readStored<CartItem[]>(local, cartKey)
  return Array.isArray(stored) ? stored.filter((i) => i.variantId && i.quantity > 0) : []
}

let items = read()

function save(next: CartItem[]) {
  items = next
  store(local, cartKey, next)
  listeners.forEach((listener) => listener())
}

// Another tab changed the cart.
window.addEventListener('storage', (e) => {
  if (e.key !== cartKey) return
  items = read()
  listeners.forEach((listener) => listener())
})

export const useCart = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => void listeners.delete(listener)
    },
    () => items,
  )

export function addToCart(item: CartItem) {
  const existing = items.find((i) => lineKey(i) === lineKey(item))
  save(
    existing
      ? items.map((i) => (i === existing ? { ...item, quantity: roundQuantity(i.quantity + item.quantity) } : i))
      : [...items, item],
  )
}

export const setQuantity = (item: CartItem, quantity: number) =>
  save(quantity > 0 ? items.map((i) => (lineKey(i) === lineKey(item) ? { ...i, quantity } : i)) : items.filter((i) => lineKey(i) !== lineKey(item)))

/** What the server needs to know about the cart. */
export const toLines = (cart: CartItem[]) =>
  cart.map((i) => ({ variantId: i.variantId, quantity: i.quantity, ...(i.extras?.length && { extras: i.extras }), ...(i.note && { note: i.note }) }))

/** What was ordered leaves the cart. Something that was added since then stays. */
export const removeOrdered = (lines: { variantId: string; quantity: number; extras?: string[]; note?: string }[]) =>
  save(
    items
      .map((i) => ({ ...i, quantity: roundQuantity(i.quantity - (lines.find((l) => lineKey(l) === lineKey(i))?.quantity ?? 0)) }))
      .filter((i) => i.quantity > 0),
  )
