import { readScaleLabel } from '../src/features/orders/scale-label'
import { multiplyAmount } from '../src/shared/lib/amounts'
import { setShopFormat } from '../src/shared/lib/format'
import { readQuantity, writeQuantity } from '../src/shared/lib/units'
import { readFileSync } from 'node:fs'
import { expect, test } from '@playwright/test'
import { priceSale, PricingError, type PricedLine } from '../src/features/offline/pricing'
import { applyRules, type KeyedRule, type RuleLine, type RuleMoment } from '../src/features/offline/rules'
import type { Discount } from '../src/shared/lib/discount'

// A till without a connection calculates by itself. The server tests read the same file, so both always agree.

interface Case {
  currencyDecimals: number
  pricesIncludeTax: boolean
  lines: PricedLine[]
  discount?: Discount
  total: string
  tax: string
  lineTotals: string[]
}

test('a till calculates to the last unit what the server would', () => {
  const cases = JSON.parse(readFileSync(new URL('../../tests/offline-prices.json', import.meta.url), 'utf8')) as Case[]
  expect(cases.length).toBeGreaterThan(100)
  for (const { lines, discount, total, tax, lineTotals, ...rules } of cases) {
    const priced = priceSale(lines, discount, { ...rules, maxDiscountPercent: '100' })
    expect({ total: priced.total, tax: priced.tax, lineTotals: priced.lines.map((l) => l.lineTotal) }).toEqual({ total, tax, lineTotals })
  }
})

test('a till applies the rules of the shop like the server', () => {
  const cases = JSON.parse(readFileSync(new URL('../../tests/rules.json', import.meta.url), 'utf8')) as {
    currencyDecimals: number; rules: KeyedRule[]; lines: RuleLine[]; moment: RuleMoment; discounts: string[]; applied: { key: string; amount: string }[]
  }[]
  expect(cases.length).toBeGreaterThanOrEqual(300)
  for (const { rules, lines, moment, currencyDecimals, discounts, applied } of cases) {
    const result = applyRules(rules, lines, moment, currencyDecimals)
    expect({ discounts: result.discounts, applied: result.applied.map(({ key, amount }) => ({ key, amount })) }).toEqual({ discounts, applied })
  }
})

test('a till reads the label of a scale like the server', () => {
  const cases = JSON.parse(readFileSync(new URL('../../tests/scale-labels.json', import.meta.url), 'utf8')) as { code: string; prefix: string; product: string | null; quantity: string | null }[]
  expect(cases.length).toBeGreaterThan(10)
  for (const { code, prefix, product, quantity } of cases) expect(readScaleLabel(code, prefix), code).toEqual(product ? { product, quantity } : undefined)
})

test('a quantity is read as what somebody meant, or not at all', () => {
  const shop = { currency: 'VND', currencyDecimals: 0, numberFormat: '1.234,56' }
  const read = (format: string, typed: string) => {
    setShopFormat({ ...shop, numberFormat: format } as Parameters<typeof setShopFormat>[0])
    return readQuantity(typed)
  }
  for (const [format, typed, expected] of [
    ['1.234,56', '0,355', '0.355'], ['1.234,56', '0.355', '0.355'], ['1.234,56', ' 2,5 ', '2.5'], ['1.234,56', '1500', '1500'], ['1.234,56', '1.500', '1 500'], ['1.234,56', '1.500,5', '1 500,5'],
    ['1,234.56', '1.500', '1.500'], ['1,234.56', '1,500', '1 500'], ['1,234.56', '12,000,000', '12 000 000'], ['1,234.56', '2,5', '2.5'], ['1 234,56', '1,500', '1.500'],
  ] as const) expect(read(format, typed), `${typed} in ${format}`).toBe(expected)
  setShopFormat(shop as Parameters<typeof setShopFormat>[0])
  expect(writeQuantity('1.234')).toBe('1,234')
  expect([multiplyAmount('450000', '0.355', 0), multiplyAmount('45001', '0.355', 0), multiplyAmount('9.99', '1.5', 2), multiplyAmount('0.05', '0.1', 2)]).toEqual(['159750', '15975', '14.99', '0.01'])
})

test('a till refuses the same mistakes as the server', () => {
  const rules = { currencyDecimals: 0, pricesIncludeTax: true, maxDiscountPercent: '10' }
  const line = { quantity: '1', unitPrice: '1000', taxRate: '0' }
  expect(priceSale([{ ...line, discount: { percent: '10' } }], undefined, rules).total).toBe('900')
  for (const wrong of [
    { ...line, discount: { percent: '11' } }, { ...line, discount: { amount: '1001' } }, { ...line, discount: { amount: '0.5' } }, { ...line, quantity: '0' },
    { ...line, quantity: '1e3' }, { ...line, quantity: '-1' }, { ...line, quantity: '1,5' }, { ...line, discount: { percent: '101' } },
  ]) {
    expect(() => priceSale([wrong], undefined, rules), JSON.stringify(wrong)).toThrow(PricingError)
  }
})
