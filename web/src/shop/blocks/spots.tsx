import { useState } from 'react'
import { Picture } from '../components/picture'
import { Link } from '../router'
import type { Block } from '../types'
import { t } from '../../shared/i18n/t'

/** Points on a picture, and the same things in a list for everybody who does not find small points. */
export function Spots({ block, describe }: { block: Block; describe: (id: unknown) => string }) {
  const [active, setActive] = useState<number>()
  if (!block.image) return null
  const items = block.items ?? []
  const words = (i: number) => (
    <>
      <strong>{items[i]!.label}</strong>
      {items[i]!.detail && <small>{items[i]!.detail}</small>}
    </>
  )
  return (
    <div className="spots" data-side={block.side}>
      <div className="spots-picture" data-canvas>
        <Picture id={block.image} text={describe(block.image)} />
        {items.map((item, i) => (
          <button
            key={i}
            type="button"
            data-item={i}
            style={{ left: `${item.x}%`, top: `${item.y}%` }}
            aria-label={item.label || t('Point {i}', { i: i + 1 })}
            aria-expanded={active === i}
            onPointerEnter={(e) => e.pointerType === 'mouse' && setActive(i)}
            onClick={() => setActive(active === i ? undefined : i)}
          >
            {i + 1}
          </button>
        ))}
        {active !== undefined && items[active] && (
          <div className="spot-card" data-left={Number(items[active].x) > 45} data-up={Number(items[active].y) > 60} style={{ left: `${items[active].x}%`, top: `${items[active].y}%` }}>
            {words(active)}
            {items[active].link && <Link href={items[active].link}>{t('Look at it')}</Link>}
          </div>
        )}
      </div>
      {block.side !== 'none' && (
        <ol>
          {items.map((item, i) => (
            <li key={i} data-active={active === i} onPointerEnter={() => setActive(i)}>
              {item.link ? <Link href={item.link}>{words(i)}</Link> : <span>{words(i)}</span>}
            </li>
          ))}
        </ol>
      )}
    </div>
  )
}
