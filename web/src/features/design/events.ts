import { lunarDate } from './lunar'
import { complete, type Field } from './types'
import type { Item } from '../configuration/types'
import { fromWall, toWall } from '../../shared/lib/shop-time'
import { t } from '../../shared/i18n/t'

/** Moments travel in UTC and without milliseconds. */
export const toMoment = (date: Date) => date.toISOString().replace(/\.\d+Z$/, 'Z')

const day = 86_400_000

function nextLunar(month: number, dayOfMonth: number, from: Date) {
  const date = lunarDate(from.getFullYear(), month, dayOfMonth)
  return date.getTime() + day > from.getTime() ? date : lunarDate(from.getFullYear() + 1, month, dayOfMonth)
}

function nextDate(month: number, dayOfMonth: number, from: Date) {
  const date = new Date(from.getFullYear(), month - 1, dayOfMonth)
  return date.getTime() + day > from.getTime() ? date : new Date(from.getFullYear() + 1, month - 1, dayOfMonth)
}

function blackFriday(from: Date) {
  const of = (year: number) => new Date(year, 10, 23 + ((5 - new Date(year, 10, 23).getDay() + 7) % 7))
  return of(from.getFullYear()).getTime() + day > from.getTime() ? of(from.getFullYear()) : of(from.getFullYear() + 1)
}

export interface EventIdea {
  key: string
  name: string
  /** The day itself. */
  on: (now: Date) => Date
  /** How many days the shop dresses up before it, and stays that way after it. */
  before: number
  after: number
  /** The ready look, or none to keep the normal one. */
  look?: string
  theme: Item
}

const color = (accent: string, onAccent: string, highlight: string) => ({ accent, onAccent, highlight })

/** Texts are examples. Everything can be changed. */
export const eventIdeas: EventIdea[] = [
  { key: 'lunar-new-year', name: t('Lunar New Year'), on: (now) => nextLunar(1, 1, now), before: 21, after: 3, look: 'look-new-year', theme: { announcement: t('Happy new year! Order early, so it arrives before the holiday.') } },
  { key: 'valentine', name: t('Valentine\'s Day'), on: (now) => nextDate(2, 14, now), before: 10, after: 0, theme: { ...color('#b0184a', '#ffffff', '#b0184a'), falling: 'hearts', announcement: t('For the one you like: we wrap it for free.') } },
  { key: 'womens-day', name: t('Women\'s Day, March 8'), on: (now) => nextDate(3, 8, now), before: 7, after: 0, look: 'look-petal', theme: { falling: 'peach', announcement: t('Something nice for March 8.') } },
  { key: 'reunification-day', name: t('April 30 and May 1'), on: (now) => nextDate(4, 30, now), before: 3, after: 1, theme: { falling: 'confetti', announcement: t('Long weekend: we are open.') } },
  { key: 'childrens-day', name: t('Children\'s Day'), on: (now) => nextDate(6, 1, now), before: 7, after: 0, look: 'look-playroom', theme: { falling: 'bubbles', announcement: t('June 1 belongs to the children.') } },
  { key: 'mid-autumn', name: t('Mid-Autumn Festival'), on: (now) => nextLunar(8, 15, now), before: 14, after: 0, theme: { ...color('#8a3a0c', '#ffffff', '#8a3a0c'), falling: 'leaves', announcement: t('Lanterns, moon cakes and a full moon.') } },
  { key: 'vietnamese-womens-day', name: t('Vietnamese Women\'s Day, October 20'), on: (now) => nextDate(10, 20, now), before: 7, after: 0, look: 'look-petal', theme: { falling: 'peach', announcement: t('Something nice for October 20.') } },
  { key: 'singles-day', name: t('Sale 11.11'), on: (now) => nextDate(11, 11, now), before: 0, after: 0, look: 'look-sprint', theme: { falling: 'confetti', announcement: t('11.11: only today.') } },
  { key: 'teachers-day', name: t('Teachers\' Day, November 20'), on: (now) => nextDate(11, 20, now), before: 7, after: 0, theme: { announcement: t('Say thank you to a teacher.') } },
  { key: 'black-friday', name: t('Black Friday'), on: blackFriday, before: 0, after: 2, look: 'look-night-counter', theme: { announcement: t('Black Friday: until Sunday night.') } },
  { key: 'christmas', name: t('Christmas'), on: (now) => nextDate(12, 25, now), before: 21, after: 0, theme: { ...color('#1c5a3a', '#ffffff', '#a81e22'), falling: 'snow', announcement: t('Order until December 22, and it arrives before Christmas.') } },
]

/** The first and the last moment, from midnight to midnight in the shop. */
export function windowOf(idea: EventIdea, now = new Date()) {
  // The ideas count in days. What day it is depends on the shop, too.
  const date = idea.on(new Date(toWall(now)))
  const at = (days: number) => {
    const midnight = new Date(date.getFullYear(), date.getMonth(), date.getDate() + days)
    const two = (n: number) => String(n).padStart(2, '0')
    return fromWall(`${midnight.getFullYear()}-${two(midnight.getMonth() + 1)}-${two(midnight.getDate())}T00:00`)
  }
  return { from: toMoment(at(-idea.before)), to: toMoment(at(idea.after + 1)) }
}

export type EventState = 'Now' | 'Planned' | 'Over'

export function stateOf(event: Item, now = Date.now()): EventState {
  const [from, to] = [Date.parse(String(event.from)), Date.parse(String(event.to))]
  return to <= now ? 'Over' : from <= now ? 'Now' : 'Planned'
}

/** Two events at the same time would leave open which one people see. */
export const overlapOf = (key: string, events: Record<string, Item>) =>
  Object.entries(events).find(([other, e]) => other !== key && String(e.from) < String(events[key]!.to) && String(events[key]!.from) < String(e.to))?.[1]

/** What belongs to the shop, and not to a look. */
export const ownedByShop = ['logo', 'logoHeight', 'announcement', 'footerNote']

/**
 * What an event has to change so that the shop gets exactly this look. The normal look can have values that the ready one
 * does not mention, such as capital letters, and they would shine through.
 */
export function lookOver(normal: Item, look: Item, fields: Field[]): Item {
  const [from, to] = [complete(fields, normal), complete(fields, look)]
  return Object.fromEntries(Object.entries(to).filter(([key, value]) => !ownedByShop.includes(key) && value !== from[key]))
}
