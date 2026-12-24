import type { Discount } from '../../shared/lib/discount'
import { t } from '../../shared/i18n/t'

export interface PricedLine {
  quantity: string
  unitPrice: string
  taxRate: string
  discount?: Discount
  /** What the rules of the shop take off the line. */
  ruleDiscount?: string
}

export interface PriceRules {
  currencyDecimals: number
  pricesIncludeTax: boolean
  maxDiscountPercent: string
}

export interface Priced {
  subtotal: string
  discount: string
  tax: string
  total: string
  lines: { discount: string; tax: string; lineTotal: string }[]
}

/** The cashier has to change something first. */
export class PricingError extends Error {}

interface Scaled {
  digits: bigint
  scale: number
}

export function read(text: string): Scaled {
  if (!/^\d{1,12}(\.\d{1,6})?$/.test(text)) throw new PricingError(t('“{text}” is not a number.', { text }))
  const [whole = '0', fraction = ''] = text.split('.')
  return { digits: BigInt(whole + fraction), scale: fraction.length }
}

export const power = (scale: number) => 10n ** BigInt(scale)

/** Halves round up. Nothing here is negative, so that is the same as on the server (rule 1.2). */
export const divide = (amount: bigint, by: bigint) => (2n * amount + by) / (2n * by)
export const sum = (amounts: bigint[]) => amounts.reduce((total, amount) => total + amount, 0n)

/** Whole smallest units of the currency as an amount, such as 1250 cents as 12.5. */
export function writeUnits(units: bigint, decimals: number) {
  if (decimals === 0) return String(units)
  const text = String(units).padStart(decimals + 1, '0')
  const fraction = text.slice(-decimals).replace(/0+$/, '')
  return text.slice(0, -decimals) + (fraction && `.${fraction}`)
}

/**
 * Calculates a sale exactly as SalePricing on the server does. Only for a till without a connection: the server checks
 * the result once the sale arrives. Both are tested with tests/offline-prices.json. Amounts are whole smallest units of
 * the currency, so nothing is a floating point number.
 */
export function priceSale(lines: PricedLine[], orderDiscount: Discount | undefined, rules: PriceRules): Priced {
  const { currencyDecimals } = rules
  const toUnits = (value: Scaled, by = 1n) => divide(value.digits * power(currencyDecimals), power(value.scale) * by)
  const write = (units: bigint) => writeUnits(units, currencyDecimals)
  const percentOf = (units: bigint, percent: string) => {
    const { digits, scale } = read(percent)
    if (digits > 100n * power(scale)) throw new PricingError(t('A discount can be at most 100%.'))
    return divide(units * digits, 100n * power(scale))
  }
  const discountOf = (units: bigint, discount: Discount | undefined) => {
    if (discount?.percent !== undefined) return percentOf(units, discount.percent)
    if (discount?.amount === undefined) return 0n
    const amount = read(discount.amount)
    if (amount.scale > currencyDecimals) throw new PricingError(t('The discount can have at most {currencyDecimals} decimal places.', { currencyDecimals }))
    return toUnits(amount)
  }

  const gross = lines.map((line) => {
    const [price, quantity] = [read(line.unitPrice), read(line.quantity)]
    if (quantity.digits === 0n) throw new PricingError(t('A quantity must be more than 0.'))
    return toUnits({ digits: price.digits * quantity.digits, scale: price.scale + quantity.scale })
  })
  const ruled = lines.map((line, i) => {
    const less = line.ruleDiscount === undefined ? 0n : toUnits(read(line.ruleDiscount))
    return less > gross[i]! ? gross[i]! : less
  })
  const full = gross.map((amount, i) => amount - ruled[i]!)
  const lineDiscounts = lines.map((line, i) => discountOf(full[i]!, line.discount))
  const reduced = full.map((amount, i) => amount - lineDiscounts[i]!)
  const subtotal = sum(reduced)
  const discount = discountOf(subtotal, orderDiscount)
  if (reduced.some((amount) => amount < 0n) || discount > subtotal) throw new PricingError(t('A discount cannot be more than the price.'))

  // Exactly the allowed percentage on every line can be a little more in total, because each line is rounded.
  const allowed = [percentOf(sum(full), rules.maxDiscountPercent), sum(full.map((amount) => percentOf(amount, rules.maxDiscountPercent)))]
  if (allowed.every((most) => sum(lineDiscounts) + discount > most)) {
    throw new PricingError(t('All discounts together can take at most {maxDiscountPercent}% off this sale.', { maxDiscountPercent: rules.maxDiscountPercent }))
  }

  // Each part is the difference between two rounded running totals, so all parts add up exactly (rule 1.5).
  const upTo = (done: bigint) => (subtotal === 0n ? 0n : divide(discount * done, subtotal))
  let before = 0n
  const priced = lines.map((line, i) => {
    const share = upTo(before + reduced[i]!) - upTo(before)
    before += reduced[i]!
    const price = reduced[i]! - share
    const { digits, scale } = read(line.taxRate)
    const hundred = 100n * power(scale)
    const tax = divide(price * digits, rules.pricesIncludeTax ? hundred + digits : hundred)
    return { discount: ruled[i]! + lineDiscounts[i]! + share, tax, lineTotal: rules.pricesIncludeTax ? price : price + tax }
  })
  return {
    subtotal: write(sum(gross)),
    discount: write(sum(priced.map((l) => l.discount))),
    tax: write(sum(priced.map((l) => l.tax))),
    total: write(sum(priced.map((l) => l.lineTotal))),
    lines: priced.map((l) => ({ discount: write(l.discount), tax: write(l.tax), lineTotal: write(l.lineTotal) })),
  }
}
