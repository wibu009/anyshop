import type { RuleValue } from '../offline/rules'
import { t } from '../../shared/i18n/t'

export interface RuleTemplate {
  title: string
  hint: string
  /** The unit is the smallest amount of the currency. */
  make: (kind: string, other: string, amount: (vnd: number) => number, unit: number) => RuleValue
}

/** What many shops want. Each is a start: everything in it can change before anybody saves it. */
export const ruleTemplates: { group: string; templates: RuleTemplate[] }[] = [
  {
    group: t('Cheaper'),
    templates: [
      { title: t('Buy 2, get 1 free'), hint: t('The cheapest of every 3 pieces'), make: (kind) => ({ name: t('Buy 2, get 1 free'), then: { do: 'cheapestFree', every: 3, kind } }) },
      { title: t('Big basket'), hint: t('A percentage off from an amount on'), make: (_, __, amount) => ({ name: t('Thank you for a big order'), if: [{ what: 'amount', atLeast: amount(500_000) }], then: { do: 'percent', percent: 5 } }) },
      { title: t('Many pieces'), hint: t('A wholesale price from 10 pieces on'), make: (kind) => ({ name: t('Wholesale price'), if: [{ what: 'pieces', atLeast: 10, kind }], then: { do: 'percent', percent: 15, kind } }) },
      { title: t('Happy hour'), hint: t('Some hours on some days'), make: () => ({ name: t('Happy hour'), where: 'counter', days: ['mon', 'tue', 'wed', 'thu', 'fri'], after: '14:00', before: '17:00', then: { do: 'percent', percent: 10 } }) },
      { title: t('Goes together'), hint: t('Cheaper if somebody buys both'), make: (kind, other, amount) => ({ name: t('Better together'), if: [{ what: 'pieces', atLeast: 1, kind }, { what: 'pieces', atLeast: 1, kind: other }], then: { do: 'amount', amount: amount(20_000) } }) },
      { title: t('Discount code'), hint: t('Only for customers who have the code'), make: () => ({ name: t('Welcome'), code: 'WELCOME10', usesPerCustomer: 1, then: { do: 'percent', percent: 10 } }) },
      { title: t('Free delivery'), hint: t('From an amount on, in the web shop'), make: (_, __, amount) => ({ name: t('Free delivery'), where: 'web', if: [{ what: 'amount', atLeast: amount(300_000) }], then: { do: 'freeDelivery' } }) },
    ],
  },
  {
    group: t('House rules'),
    templates: [
      { title: t('Not too many'), hint: t('At most 2 in one sale'), make: (kind) => ({ name: t('At most 2 in one sale'), if: [{ what: 'pieces', atLeast: 3, kind }], then: { do: 'refuse', text: t('At most 2 pieces in one sale.') } }) },
      { title: t('Smallest order'), hint: t('Below it, nobody can order'), make: (_, __, amount, unit) => ({ name: t('Smallest order'), where: 'web', if: [{ what: 'amount', atMost: Number((amount(50_000) - unit).toFixed(3)) }], then: { do: 'refuse', text: t('This order is too small. Add something, please.') } }) },
      { title: t('Check the age'), hint: t('Somebody has to confirm it'), make: (kind) => ({ name: t('Adults only'), if: [{ what: 'pieces', atLeast: 1, kind }], then: { do: 'confirm', text: t('The customer is 18 or older.') } }) },
      { title: t('Not at night'), hint: t('Some goods only at some hours'), make: (kind) => ({ name: t('Not at night'), after: '22:00', before: '08:00', if: [{ what: 'pieces', atLeast: 1, kind }], then: { do: 'refuse', text: t('We do not sell this between 22:00 and 8:00.') } }) },
      { title: t('Tell the cashier'), hint: t('A reminder at the right moment'), make: (_, __, amount) => ({ name: t('Gift bag'), where: 'counter', if: [{ what: 'amount', atLeast: amount(1_000_000) }], then: { do: 'remind', text: t('Offer a gift bag.') } }) },
      { title: t('Empty rule'), hint: t('Put it together yourself'), make: () => ({ name: '', then: { do: 'percent', percent: 10 } }) },
    ],
  },
]
