import { useState } from 'react'
import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'

export interface Column {
  key: string
  /** Below the column, if there is room. */
  label: string
  title: string
  value: number
  /** The exact value, as people read it. */
  text: string
}

const compact = new Intl.NumberFormat(language, { notation: 'compact', maximumFractionDigits: 1 })

/** Clean steps such as 0, 50K, 100K that cover all values. Zero is always one of them. */
function ticksFor(values: number[]) {
  const [low, high] = [Math.min(0, ...values), Math.max(0, ...values)]
  const rough = (high - low) / 3 || 1
  const power = 10 ** Math.floor(Math.log10(rough))
  const step = [1, 2, 2.5, 5, 10].map((n) => n * power).find((n) => n >= rough)!
  const first = Math.floor(low / step)
  return Array.from({ length: Math.ceil(high / step) - first + 1 }, (_, i) => (first + i) * step)
}

/** One measure over time. The table next to it has the same numbers, so nothing here is only for people who can see it. */
export function ColumnChart({ title, columns }: { title: string; columns: Column[] }) {
  const [active, setActive] = useState<number>()
  const ticks = ticksFor(columns.map((c) => c.value))
  const [low, high] = [ticks[0]!, ticks.at(-1)! || 1]
  const place = (value: number) => ((value - low) / (high - low)) * 100
  const every = Math.ceil(columns.length / 10)
  const shown = active === undefined ? undefined : columns[active]
  return (
    <figure className="chart">
      <figcaption>{title}</figcaption>
      <div className="chart-plot" role="img" aria-label={t('{title}. The table below has the numbers.', { title })} onPointerLeave={() => setActive(undefined)}>
        {ticks.map((tick) => (
          <div key={tick} className="chart-tick" data-zero={tick === 0} style={{ bottom: `${place(tick)}%` }}>
            <span>{compact.format(tick)}</span>
          </div>
        ))}
        <div className="chart-columns">
          {columns.map((column, i) => (
            <div key={column.key} className="chart-slot" data-active={i === active} onPointerEnter={() => setActive(i)}>
              <div
                className="chart-column"
                data-negative={column.value < 0}
                style={{ bottom: `${place(Math.min(0, column.value))}%`, height: `${place(Math.abs(column.value) + low)}%` }}
              />
              {i % every === 0 && <span className="chart-label">{column.label}</span>}
            </div>
          ))}
        </div>
        {shown && (
          <div className="chart-tip" style={active! < columns.length / 2 ? { left: `${((active! + 1) / columns.length) * 100}%` } : { right: `${(1 - active! / columns.length) * 100}%` }}>
            <strong>{shown.text}</strong>
            <span>{shown.title}</span>
          </div>
        )}
      </div>
    </figure>
  )
}
