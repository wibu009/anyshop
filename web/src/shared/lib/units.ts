import { formatMoney, formatNumber } from './format'

/** What a quantity, a price and a cost are about. Everything but pieces can be divided. */
export type Unit = 'Piece' | 'Kilogram' | 'Meter' | 'Liter'

const signs: Record<Unit, string> = { Piece: '', Kilogram: 'kg', Meter: 'm', Liter: 'l' }

/** @param unit Missing in what a browser saved before there were units. */
export const isDivided = (unit?: Unit) => unit !== undefined && unit !== 'Piece'

export const signOf = (unit?: Unit) => signs[unit ?? 'Piece']

/** Such as "3" or "0.35 kg". */
export const formatQuantity = (quantity: string, unit?: Unit) => `${formatNumber(quantity, 3)}${isDivided(unit) ? ` ${signs[unit!]}` : ''}`

/** Such as "20,000 / kg". */
export const formatPrice = (price: string, unit?: Unit, currency?: string) => `${formatMoney(price, currency)}${isDivided(unit) ? ` / ${signs[unit!]}` : ''}`

/** What somebody typed. Many people write a comma where the server wants a dot. */
export const readQuantity = (typed: string) => typed.trim().replace(',', '.')

/** Without the small errors of floating point numbers. */
export const roundQuantity = (quantity: number) => Math.round(quantity * 1000) / 1000
