import { formatMoney, formatNumber, shopSigns } from './format'

/** What a quantity, a price and a cost are about. Everything but pieces can be divided. */
export type Unit = 'Piece' | 'Kilogram' | 'Meter' | 'Liter'

const signs: Record<Unit, string> = { Piece: '', Kilogram: 'kg', Meter: 'm', Liter: 'l' }

/** @param unit Missing in what a browser saved before there were units. */
export const isDivided = (unit?: Unit) => unit !== undefined && unit !== 'Piece'

export const signOf = (unit?: Unit) => signs[unit ?? 'Piece']

/** Such as "3" or "0.35 kg". */
export const formatQuantity = (quantity: string, unit?: Unit) => `${formatNumber(quantity, 3)}${isDivided(unit) ? ` ${signs[unit!]}` : ''}`

/** What is in a bundle, such as "2 × Tea, 1 × Cup". */
export const describeParts = (parts: { name: string; amount: string }[]) => parts.map((p) => `${formatQuantity(p.amount)} × ${p.name}`).join(', ')

/** Such as "20,000 / kg". */
export const formatPrice = (price: string, unit?: Unit, currency?: string) => `${formatMoney(price, currency)}${isDivided(unit) ? ` / ${signs[unit!]}` : ''}`

/**
 * What somebody typed. Many people write a comma where the server wants a dot. Where this shop writes a thousand as 1.000 or 1,000, nobody can
 * tell what they mean, so it becomes something that the server refuses: one instead of a thousand would be worse.
 */
export function readQuantity(typed: string) {
  const text = typed.trim()
  const [thousands] = shopSigns()
  const groups = text.split(thousands)
  const isGrouped = groups.length > 1 && /^[1-9]\d{0,2}$/.test(groups[0]!) && groups.slice(1).every((g, i, all) => (i === all.length - 1 ? /^\d{3}(\D|$)/ : /^\d{3}$/).test(g))
  return isGrouped ? groups.join(' ') : text.replace(',', '.')
}

/** For a field that somebody can change: the number of the server with the decimal sign of the shop, and nothing between thousands. */
export const writeQuantity = (quantity: string) => quantity.replace('.', shopSigns()[1])

/** Without the small errors of floating point numbers. */
export const roundQuantity = (quantity: number) => Math.round(quantity * 1000) / 1000
