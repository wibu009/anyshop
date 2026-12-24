import { useLayoutEffect, useRef, useState } from 'react'
import { imageUrl } from '../components/picture'
import type { Block } from '../types'

/** One word that is exactly as wide as its place, whatever the font and the screen are. */
export function GiantWord({ block }: { block: Block }) {
  const word = useRef<HTMLSpanElement>(null)
  const [fit, setFit] = useState(0.2)
  const text = String(block.text ?? '')
  useLayoutEffect(() => {
    const measure = () => {
      const span = word.current
      if (!span) return
      const size = parseFloat(getComputedStyle(span).fontSize)
      if (span.offsetWidth > 0) setFit(size / span.offsetWidth)
    }
    measure()
    // The font of the shop arrives later than the word.
    document.fonts.addEventListener('loadingdone', measure)
    return () => document.fonts.removeEventListener('loadingdone', measure)
  }, [text])
  if (!text) return null
  const picture = block.fill === 'picture' && block.image ? { backgroundImage: `url(${imageUrl(String(block.image))})` } : undefined
  return (
    <p className="giant-word" data-fill={block.fill} data-picture={Boolean(picture)}>
      <span ref={word} style={{ fontSize: `${fit * 99}cqw`, ...picture }}>
        {text}
      </span>
    </p>
  )
}
