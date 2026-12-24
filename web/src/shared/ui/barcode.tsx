import { useMemo } from 'react'
import { renderSVG } from 'uqr'
import { code128 } from '../lib/code-128'

/** A code that the scanner at the counter reads: bars, or a square one for texts that bars cannot say. */
export function Barcode({ text }: { text: string }) {
  const bars = useMemo(() => code128(text), [text])
  const square = useMemo(() => (bars ? undefined : renderSVG(text, { border: 1 })), [bars, text])
  if (!bars) return <img className="barcode square" src={`data:image/svg+xml,${encodeURIComponent(square!)}`} alt={text} />
  // Ten empty parts on both sides, or a scanner does not see where the code begins.
  const quiet = 10
  const width = bars.reduce((sum, part) => sum + part, 0) + 2 * quiet
  let x = quiet
  return (
    <svg className="barcode" viewBox={`0 0 ${width} 40`} preserveAspectRatio="none" role="img" aria-label={text} shapeRendering="crispEdges">
      {bars.map((part, i) => {
        const bar = i % 2 === 0 && <rect key={i} x={x} y={0} width={part} height={40} />
        x += part
        return bar
      })}
    </svg>
  )
}
