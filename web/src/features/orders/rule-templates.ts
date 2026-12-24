import type { RuleValue } from '../offline/rules'

export interface RuleTemplate {
  title: string
  hint: string
  /** The unit is the smallest amount of the currency. */
  make: (kind: string, other: string, amount: (vnd: number) => number, unit: number) => RuleValue
}

/** What many shops want. Each is a start: everything in it can change before anybody saves it. */
export const ruleTemplates: { group: string; templates: RuleTemplate[] }[] = [
  {
    group: 'Cheaper',
    templates: [
      { title: 'Buy 2, get 1 free', hint: 'The cheapest of every 3 pieces', make: (kind) => ({ name: 'Buy 2, get 1 free', then: { do: 'cheapestFree', every: 3, kind } }) },
      { title: 'Big basket', hint: 'A percentage off from an amount on', make: (_, __, amount) => ({ name: 'Thank you for a big order', if: [{ what: 'amount', atLeast: amount(500_000) }], then: { do: 'percent', percent: 5 } }) },
      { title: 'Many pieces', hint: 'A wholesale price from 10 pieces on', make: (kind) => ({ name: 'Wholesale price', if: [{ what: 'pieces', atLeast: 10, kind }], then: { do: 'percent', percent: 15, kind } }) },
      { title: 'Happy hour', hint: 'Some hours on some days', make: () => ({ name: 'Happy hour', where: 'counter', days: ['mon', 'tue', 'wed', 'thu', 'fri'], after: '14:00', before: '17:00', then: { do: 'percent', percent: 10 } }) },
      { title: 'Goes together', hint: 'Cheaper if somebody buys both', make: (kind, other, amount) => ({ name: 'Better together', if: [{ what: 'pieces', atLeast: 1, kind }, { what: 'pieces', atLeast: 1, kind: other }], then: { do: 'amount', amount: amount(20_000) } }) },
      { title: 'Free delivery', hint: 'From an amount on, in the web shop', make: (_, __, amount) => ({ name: 'Free delivery', where: 'web', if: [{ what: 'amount', atLeast: amount(300_000) }], then: { do: 'freeDelivery' } }) },
    ],
  },
  {
    group: 'House rules',
    templates: [
      { title: 'Not too many', hint: 'At most 2 in one sale', make: (kind) => ({ name: 'At most 2 in one sale', if: [{ what: 'pieces', atLeast: 3, kind }], then: { do: 'refuse', text: 'At most 2 pieces in one sale.' } }) },
      { title: 'Smallest order', hint: 'Below it, nobody can order', make: (_, __, amount, unit) => ({ name: 'Smallest order', where: 'web', if: [{ what: 'amount', atMost: Number((amount(50_000) - unit).toFixed(3)) }], then: { do: 'refuse', text: 'This order is too small. Add something, please.' } }) },
      { title: 'Check the age', hint: 'Somebody has to confirm it', make: (kind) => ({ name: 'Adults only', if: [{ what: 'pieces', atLeast: 1, kind }], then: { do: 'confirm', text: 'The customer is 18 or older.' } }) },
      { title: 'Not at night', hint: 'Some goods only at some hours', make: (kind) => ({ name: 'Not at night', after: '22:00', before: '08:00', if: [{ what: 'pieces', atLeast: 1, kind }], then: { do: 'refuse', text: 'We do not sell this between 22:00 and 8:00.' } }) },
      { title: 'Tell the cashier', hint: 'A reminder at the right moment', make: (_, __, amount) => ({ name: 'Gift bag', where: 'counter', if: [{ what: 'amount', atLeast: amount(1_000_000) }], then: { do: 'remind', text: 'Offer a gift bag.' } }) },
      { title: 'Empty rule', hint: 'Put it together yourself', make: () => ({ name: '', then: { do: 'percent', percent: 10 } }) },
    ],
  },
]
