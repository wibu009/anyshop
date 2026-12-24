import type { Column } from './column-chart'
import { formatDay } from './period'
import type { SalesReport } from './types'
import { addSigned } from '../../shared/lib/amounts'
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
