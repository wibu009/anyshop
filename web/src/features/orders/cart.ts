import { isDivided, readQuantity, writeQuantity } from '../../shared/lib/units'
import type { SaleLine } from './types'
import type { CatalogItem } from '../catalog/use-catalog'
import { readDiscount } from '../../shared/lib/discount'

/** What selling needs to know about a product. */
export type SellItem = Pick<CatalogItem, 'id' | 'name' | 'sku' | 'price' | 'unit' | 'hasSerials' | 'hasStock' | 'isBundle' | 'extras' | 'isArchived'> & { product: Pick<CatalogItem['product'], 'name' | 'imageIds'> & Partial<Pick<CatalogItem['product'], 'categoryId'>>; salePrice?: string | null; isIngredient?: boolean; isBundle?: boolean }

export interface CartLine {
  id: number
  variantId: string
  hasSerials: boolean
  quantity: string
  serial: string
  discount: string
  /** Missing in sales that waited since before there were extras. */
  extras?: string[]
  note?: string
}

/** What a cashier has put together, exactly as typed. */
export interface Cart {
  lines: CartLine[]
  discount: string
  discountReason: string
}

export const emptyCart: Cart = { lines: [], discount: '', discountReason: '' }

/**
 * Adds a product. The same product again makes the quantity larger, but every serial number, everything with extras and every bag from the
 * scale has its own line.
 * @param weighed From the label of a scale. Without it, somebody has to type what the scale says.
 */
export function addToCart(cart: Cart, item: SellItem, serial = '', weighed = ''): Cart {
  const existing = cart.lines.find((l) => l.variantId === item.id && (item.hasSerials ? l.serial === serial : !l.extras?.length && !l.note?.trim()))
  if (existing && !isDivided(item.unit)) {
    if (item.hasSerials) return cart
    const quantity = /^\d+$/.test(existing.quantity) ? String(Number(existing.quantity) + 1) : '1'
    return { ...cart, lines: cart.lines.map((l) => (l === existing ? { ...l, quantity } : l)) }
  }
  const id = Math.max(-1, ...cart.lines.map((l) => l.id)) + 1
  const line = { id, variantId: item.id, hasSerials: item.hasSerials, quantity: isDivided(item.unit) ? writeQuantity(weighed) : '1', serial, discount: '' }
  return { ...cart, lines: [...cart.lines, line] }
}

const isComplete = (cart: Cart) => cart.lines.every((l) => (l.hasSerials ? l.serial : l.quantity).trim())

/**
 * What the server needs to know, or undefined while something is missing.
 * @param ordered What a table ordered before and pays now.
 */
export function readCart(cart: Cart, ordered: SaleLine[] = []) {
  if (cart.lines.length + ordered.length === 0 || !isComplete(cart)) return undefined
  return {
    lines: ordered.concat(cart.lines.map(
      (l): SaleLine => ({
        variantId: l.variantId,
        ...(l.hasSerials ? { serial: l.serial } : { quantity: readQuantity(l.quantity) }),
        ...(l.extras?.length && { extras: l.extras }),
        ...(l.note?.trim() && { note: l.note.trim() }),
        ...(l.discount.trim() && { discount: readDiscount(l.discount) }),
      }),
    )),
    ...(cart.discount.trim() && { discount: readDiscount(cart.discount) }),
  }
}
