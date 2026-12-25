import { divide, power, read, sum, writeUnits } from './pricing'
import type { AppliedRule } from '../orders/types'
import { toWall } from '../../shared/lib/shop-time'

export interface RuleGoods {
  kind?: string
  product?: string
}

export interface RuleCondition extends RuleGoods {
  what: 'amount' | 'pieces' | 'products'
  atLeast?: number
  atMost?: number
}

export interface RuleEffect extends RuleGoods {
  do: 'percent' | 'amount' | 'cheapestFree' | 'freeDelivery' | 'refuse' | 'confirm' | 'remind'
  percent?: number
  amount?: number
  every?: number
  text?: string
}

/** A rule of the shop as it is written in the configuration. */
export interface RuleValue {
  name: string
  where?: 'everywhere' | 'counter' | 'web'
  from?: string
  to?: string
  days?: string[]
  after?: string
  before?: string
  if?: RuleCondition[]
  then: RuleEffect
  alone?: boolean
  position?: number
  /** Only for customers who have it. A till without a connection does not get such a rule. */
  code?: string
  uses?: number
  usesPerCustomer?: number
}

export interface KeyedRule {
  key: string
  value: RuleValue
}

export interface RuleLine {
  kind: string
  product: string
  quantity: string
  unitPrice: string
  /** Sold by weight, length or volume. Then the whole line counts as one piece, and nobody gets it for free (rule 2.8). */
  isDivided?: boolean
}

export interface RuleMoment {
  place: 'counter' | 'web'
  /** The business day, such as 2026-12-24. */
  day: string
  /** What a calendar on the wall shows. It can be the day after the business day. */
  date: string
  /** On the clock of the shop, such as 18:30. */
  time: string
}

export const weekDays = ['sun', 'mon', 'tue', 'wed', 'thu', 'fri', 'sat']

/** The place in the calendar and on the clock of the shop. */
export function momentOf(at: Date, dayStartHour: number): RuleMoment {
  const wall = toWall(at)
  return { place: 'counter', day: new Date(Date.parse(`${wall}Z`) - dayStartHour * 3_600_000).toISOString().slice(0, 10), date: wall.slice(0, 10), time: wall.slice(11, 16) }
}

const dayBefore = (date: string) => new Date(Date.parse(`${date}T00:00Z`) - 86_400_000).toISOString().slice(0, 10)

const has = (of: RuleGoods, line: RuleLine) => (of.product ? of.product.toLowerCase() === line.product.toLowerCase() : !of.kind || of.kind === line.kind)
const isDiscount = ({ then }: RuleValue) => then.do === 'percent' || then.do === 'amount' || then.do === 'cheapestFree'

function counts(rule: RuleValue, { place, day: businessDay, date, time }: RuleMoment) {
  const { where = 'everywhere', from = '', to = '9999', days = [], after = '00:00', before } = rule
  const isTime = before === undefined ? time >= after : after <= before ? time >= after && time < before : time >= after || time < before
  // A night belongs to the day on which it began.
  const day = before === undefined || after <= before ? businessDay : time < before ? dayBefore(date) : date
  return isTime && (where === 'everywhere' || where === place) && day >= from && day <= to && (days.length === 0 || days.includes(weekDays[new Date(`${day}T00:00Z`).getUTCDay()]!))
}

/**
 * Does the same as RuleBook on the server, for a till without a connection. Both are tested with tests/rules.json, so
 * change them together. Amounts are whole smallest units of the currency.
 */
export function applyRules(rules: KeyedRule[], lines: RuleLine[], moment: RuleMoment, decimals: number): { discounts: string[]; applied: AppliedRule[] } {
  const toUnits = (text: string) => {
    const { digits, scale } = read(text)
    return divide(digits * power(decimals), power(scale))
  }
  const quantities = lines.map((l) => read(l.quantity))
  const prices = lines.map((l) => read(l.unitPrice))
  const full = lines.map((_, i) => divide(prices[i]!.digits * quantities[i]!.digits * power(decimals), power(prices[i]!.scale + quantities[i]!.scale)))
  /** Quantities with 6 decimal places, so they can be added. */
  const fine = (i: number) => quantities[i]!.digits * power(6 - quantities[i]!.scale)
  const pieces = (i: number) => (lines[i]!.isDivided ? power(6) : fine(i))

  const isTrue = (condition: RuleCondition) => {
    const those = lines.flatMap((line, i) => (has(condition, line) ? [i] : []))
    const [value, scale] =
      condition.what === 'amount' ? [sum(those.map((i) => full[i]!)), decimals]
      : condition.what === 'pieces' ? [sum(those.map(pieces)), 6]
      : [BigInt(new Set(those.map((i) => lines[i]!.product)).size), 0]
    const compare = (limit: number) => {
      const { digits, scale: places } = read(String(limit))
      const difference = value * power(places) - digits * power(scale)
      return difference < 0n ? -1 : difference > 0n ? 1 : 0
    }
    return (condition.atLeast === undefined || compare(condition.atLeast) >= 0) && (condition.atMost === undefined || compare(condition.atMost) <= 0)
  }

  const discount = ({ then }: RuleValue, left: bigint[]) => {
    let those = lines.flatMap((line, i) => (has(then, line) ? [i] : []))
    const less = lines.map(() => 0n)
    if (then.do === 'percent') {
      const { digits, scale } = read(String(then.percent))
      for (const i of those) less[i] = divide(left[i]! * digits, 100n * power(scale))
      return less
    }
    let amount = 0n
    if (then.do === 'amount') amount = toUnits(String(then.amount))
    else {
      those = those.filter((i) => !lines[i]!.isDivided)
      let free = sum(those.map(fine)) / power(6) / BigInt(then.every!)
      // An earlier rule can have made a piece cheaper already, so only what is left of it can be free.
      const compare = (a: number, b: number) => {
        const [first, second] = [left[a]! * fine(b), left[b]! * fine(a)]
        return first < second ? -1 : first > second ? 1 : a - b
      }
      const cheapest = those.toSorted(compare)
      for (const i of cheapest) {
        const whole = fine(i) / power(6)
        const pieces = whole < free ? whole : free
        amount += divide(left[i]! * pieces * power(6), fine(i))
        free -= pieces
      }
    }
    // Every piece gets its share (rule 1.5).
    const whole = sum(those.map((i) => left[i]!))
    if (amount > whole) amount = whole
    let before = 0n
    for (const i of those) {
      const upTo = (done: bigint) => (whole === 0n ? 0n : divide(amount * done, whole))
      less[i] = upTo(before + left[i]!) - upTo(before)
      before += left[i]!
    }
    return less
  }

  const combine = (together: KeyedRule[]) => {
    const taken = lines.map(() => 0n)
    const amounts = new Map<string, bigint>()
    for (const { key, value } of together) {
      const less = discount(value, full.map((amount, i) => amount - taken[i]!))
      if (sum(less) === 0n) continue
      amounts.set(key, sum(less))
      less.forEach((amount, i) => (taken[i]! += amount))
    }
    return { taken, amounts }
  }

  const fitting = rules
    .filter(({ value }) => counts(value, moment) && (value.if ?? []).every(isTrue))
    .toSorted((a, b) => (a.value.position ?? 0) - (b.value.position ?? 0) || (a.key < b.key ? -1 : 1))
  // Discounts that go together are one offer, and each that stands alone is another. The customer gets the best one.
  let best = combine(fitting.filter(({ value }) => isDiscount(value) && !value.alone))
  for (const alone of fitting.filter(({ value }) => isDiscount(value) && value.alone)) {
    const other = combine([alone])
    if (sum(other.taken) > sum(best.taken)) best = other
  }
  return {
    discounts: best.taken.map((amount) => writeUnits(amount, decimals)),
    applied: fitting
      .filter(({ key, value }) => !isDiscount(value) || best.amounts.has(key))
      .map(({ key, value }) => ({
        key, name: value.name, do: (value.then.do[0]!.toUpperCase() + value.then.do.slice(1)) as AppliedRule['do'], amount: writeUnits(best.amounts.get(key) ?? 0n, decimals), text: value.then.text ?? null,
      })),
  }
}
