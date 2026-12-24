import type { Column } from './column-chart'
import { formatDay } from './period'
import type { SalesReport } from './types'
import { addAmounts } from '../../shared/lib/amounts'
import { formatMoney, shopCurrency } from '../../shared/lib/format'

/** One column for each day, or for each month if there are many days. */
export function toColumns(days: SalesReport['days']): Column[] {
  if (days.length <= 62) {
    return days.map(({ day, figures }) => ({
      key: day, label: formatDay(day, { day: 'numeric', month: 'short' }), title: formatDay(day), value: Number(figures.net), text: formatMoney(figures.net, shopCurrency()),
    }))
  }
  const months = [...new Set(days.map((d) => d.day.slice(0, 7)))]
  return months.map((month) => {
    const net = addSigned(days.filter((d) => d.day.startsWith(month)).map((d) => d.figures.net))
    return {
      key: month, label: formatDay(`${month}-01`, { month: 'short' }), title: formatDay(`${month}-01`, { month: 'long', year: 'numeric' }), value: Number(net),
      text: formatMoney(net, shopCurrency()),
    }
  })
}

/** A day can be negative if more came back than was sold. */
function addSigned(amounts: string[]) {
  const [plus, minus] = [addAmounts(amounts.filter((a) => !a.startsWith('-'))), addAmounts(amounts.filter((a) => a.startsWith('-')).map((a) => a.slice(1)))]
  const digits = Math.max(plus.split('.')[1]?.length ?? 0, minus.split('.')[1]?.length ?? 0)
  const units = (text: string) => BigInt((text.split('.')[0] ?? '0') + (text.split('.')[1] ?? '').padEnd(digits, '0'))
  const difference = units(plus) - units(minus)
  const text = String(difference < 0n ? -difference : difference).padStart(digits + 1, '0')
  return (difference < 0n ? '-' : '') + (digits === 0 ? text : `${text.slice(0, -digits)}.${text.slice(-digits)}`)
}
