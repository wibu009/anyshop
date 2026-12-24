import { useState } from 'react'
import { Picture } from '../components/picture'
import type { Block } from '../types'
import { t } from '../../shared/i18n/t'

export function Compare({ block, describe }: { block: Block; describe: (id: unknown) => string }) {
  const [at, setAt] = useState(50)
  if (!block.before || !block.after) return null
  const [before, after] = [String(block.beforeName || t('Before')), String(block.afterName || t('After'))]
  return (
    <div className="compare" style={{ '--at': `${at}%` } as React.CSSProperties}>
      <Picture id={block.after} text={describe(block.after) || after} />
      <Picture id={block.before} text={describe(block.before) || before} className="compare-before" />
      <span className="compare-name">{before}</span>
      <span className="compare-name after">{after}</span>
      <span className="compare-line" aria-hidden="true" />
      <input type="range" min="0" max="100" value={at} aria-label={`${before}, ${after}`} onChange={(e) => setAt(Number(e.target.value))} />
    </div>
  )
}
