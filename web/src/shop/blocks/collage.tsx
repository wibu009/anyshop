import type { CSSProperties } from 'react'
import { Picture } from '../components/picture'
import { isPreview } from '../preview'
import { Link } from '../router'
import type { Block, BlockItem } from '../types'

/** Which piece it is, so the designer can drag it in the preview. */
const place = (item: BlockItem, index: number) => ({
  'data-item': index,
  style: {
    left: `${item.x}%`,
    top: `${item.y}%`,
    width: `${item.width}%`,
    '--size': item.size,
    rotate: `${item.turn}deg`,
  } as CSSProperties,
})

function Piece({ item, describe }: { item: BlockItem; describe: (id: unknown) => string }) {
  switch (item.what) {
    case 'picture':
      return <Picture id={item.image} text={describe(item.image)} />
    case 'button':
      return item.text ? <span className="button">{item.text}</span> : null
    case 'shape':
      return null
    default:
      return <span className="piece-words">{item.text}</span>
  }
}

/** Pieces that lie where somebody put them. All sizes follow the width, so it looks the same on every screen. */
export function Collage({ block, describe }: { block: Block; describe: (id: unknown) => string }) {
  return (
    <div className="collage" data-canvas style={{ aspectRatio: String(block.ratio) }}>
      {(block.items ?? []).map((item, i) => {
        const content = (
          <>
            <Piece item={item} describe={describe} />
            {isPreview && <span className="piece-handle" data-handle />}
          </>
        )
        const look = { className: 'piece', 'data-what': item.what, 'data-shape': item.shape, 'data-font': item.font, 'data-tone': item.tone, ...place(item, i) }
        return item.link && ['picture', 'button', 'sticker'].includes(item.what ?? '') ? (
          <Link key={i} href={item.link} {...look}>
            {content}
          </Link>
        ) : (
          <div key={i} {...look}>
            {content}
          </div>
        )
      })}
    </div>
  )
}
