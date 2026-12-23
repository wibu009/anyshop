import { useSyncExternalStore } from 'react'
import { local, readStored, store } from '../shared/lib/storage'

export interface CartItem {
  variantId: string
  slug: string
  name: string
  options: string
  imageId: string | null
  quantity: number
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
  const existing = items.find((i) => i.variantId === item.variantId)
  save(
    existing
      ? items.map((i) => (i === existing ? { ...item, quantity: i.quantity + item.quantity } : i))
      : [...items, item],
  )
}

export const setQuantity = (variantId: string, quantity: number) =>
  save(quantity > 0 ? items.map((i) => (i.variantId === variantId ? { ...i, quantity } : i)) : items.filter((i) => i.variantId !== variantId))

/** What was ordered leaves the cart. Something that was added since then stays. */
export const removeOrdered = (lines: { variantId: string; quantity: number }[]) =>
  save(
    items
      .map((i) => ({ ...i, quantity: i.quantity - (lines.find((l) => l.variantId === i.variantId)?.quantity ?? 0) }))
      .filter((i) => i.quantity > 0),
  )
