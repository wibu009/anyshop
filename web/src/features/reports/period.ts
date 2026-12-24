import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'

export interface Period {
  from: string
  to: string
}

const shift = (day: string, days: number) => {
  const date = new Date(`${day}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
const startOfMonth = (day: string) => `${day.slice(0, 8)}01`

/** Days are texts such as 2026-12-24, because they have no time and no time zone. */
export const periods: [name: string, of: (today: string) => Period][] = [
  [t('Today'), (today) => ({ from: today, to: today })],
  [t('Yesterday'), (today) => ({ from: shift(today, -1), to: shift(today, -1) })],
  [t('Last 7 days'), (today) => ({ from: shift(today, -6), to: today })],
  [t('Last 30 days'), (today) => ({ from: shift(today, -29), to: today })],
  [t('This month'), (today) => ({ from: startOfMonth(today), to: today })],
  [t('Last month'), (today) => ({ from: startOfMonth(shift(startOfMonth(today), -1)), to: shift(startOfMonth(today), -1) })],
  [t('This year'), (today) => ({ from: `${today.slice(0, 4)}-01-01`, to: today })],
]

export const formatDay = (day: string, options: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', weekday: 'short' }) =>
  new Intl.DateTimeFormat(language, { ...options, timeZone: 'UTC' }).format(new Date(`${day}T00:00:00Z`))
