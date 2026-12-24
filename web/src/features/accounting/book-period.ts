import type { PackDefinition } from './types'
import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'

export interface BookPeriod {
  name: string
  from: string
  to: string
}

const day = (year: number, month: number, date: number) => new Date(Date.UTC(year, month, date)).toISOString().slice(0, 10)

/** The last periods of a kind, the newest first. The first one is not over yet. */
export function lastPeriods(kind: PackDefinition['period'], today: string, count = 9): BookPeriod[] {
  const [year, month] = [Number(today.slice(0, 4)), Number(today.slice(5, 7)) - 1]
  const length = kind === 'month' ? 1 : kind === 'quarter' ? 3 : 12
  const start = month - (month % length)
  return Array.from({ length: count }, (_, i) => {
    const from = day(year, start - i * length, 1)
    const name =
      kind === 'year' ? from.slice(0, 4)
      : kind === 'quarter' ? t('Quarter {Math}, {from}', { Math: Math.floor((Number(from.slice(5, 7)) - 1) / 3) + 1, from: from.slice(0, 4) })
      : new Intl.DateTimeFormat(language, { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date(from))
    const to = day(year, start - (i - 1) * length, 0)
    return { name: i === 0 ? t('{name}, until today', { name }) : name, from, to: to > today ? today : to }
  })
}
