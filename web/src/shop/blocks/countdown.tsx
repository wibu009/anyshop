import { useEffect, useState } from 'react'
import { isPreview } from '../preview'
import type { Block } from '../types'
import { t } from '../../shared/i18n/t'

const units = [
  [t('days'), 86_400],
  [t('hours'), 3600],
  [t('minutes'), 60],
  [t('seconds'), 1],
] as const

/** A countdown without a moment, or one that is over. Visitors do not see it. */
export const isOver = (block: Block, eventEndsAt: string | null) =>
  block.type === 'countdown' && !isPreview && !(Date.parse(String(block.until || eventEndsAt || '')) > Date.now())

/** The seconds until then, and undefined once it is over. */
export function useSecondsUntil(moment: string) {
  const left = () => Math.floor((Date.parse(moment) - Date.now()) / 1000)
  const [seconds, setSeconds] = useState(left)
  useEffect(() => {
    const timer = setInterval(() => setSeconds(left()), 1000)
    return () => clearInterval(timer)
  })
  if (seconds > 0) return seconds
  // In the designer, a new countdown without a moment has to be visible.
  return isPreview ? 0 : undefined
}

export function Clock({ block, seconds }: { block: Block; seconds: number }) {
  let rest = seconds
  const parts = units.map(([name, size]) => {
    const count = Math.floor(rest / size)
    rest %= size
    return { name, count }
  })
  return (
    <div className="clock" data-layout={block.layout} role="timer" aria-label={parts.slice(0, 3).map((p) => `${p.count} ${p.name}`).join(', ')}>
      {parts.map(({ name, count }) => (
        <span key={name} aria-hidden="true">
          <strong key={count}>{String(count).padStart(2, '0')}</strong>
          <small>{name}</small>
        </span>
      ))}
    </div>
  )
}
