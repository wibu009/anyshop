import type { CSSProperties } from 'react'

/** Five round petals. */
const blossom = 'M7.4 6.0a4.6 4.6 0 1 0 9.2 0a4.6 4.6 0 1 0 -9.2 0M13.1 10.1a4.6 4.6 0 1 0 9.2 0a4.6 4.6 0 1 0 -9.2 0M10.9 16.9a4.6 4.6 0 1 0 9.2 0a4.6 4.6 0 1 0 -9.2 0M3.9 16.9a4.6 4.6 0 1 0 9.2 0a4.6 4.6 0 1 0 -9.2 0M1.7 10.1a4.6 4.6 0 1 0 9.2 0a4.6 4.6 0 1 0 -9.2 0'

const shapes: Record<string, { path: string; colors: string[] }> = {
  snow: { path: 'M12 1v22M2.500 6.500l19 11M21.500 6.500l-19 11M12 5 9 2.500M12 5l3-2.500M12 19l-3 2.500M12 19l3 2.500', colors: ['#ffffff', '#dcebf7'] },
  peach: { path: blossom, colors: ['#f3a3b8', '#e8718f', '#f9c9d5'] },
  apricot: { path: blossom, colors: ['#f7c62f', '#ffdc5e', '#eaa714'] },
  leaves: { path: 'M4 20C2 9 9 3 21 3c0 12-6 19-17 17', colors: ['#c8692b', '#a9862c', '#8f3d22'] },
  hearts: { path: 'M12 21S2.500 14.800 2.500 8.500A5 5 0 0 1 12 6a5 5 0 0 1 9.500 2.500C21.500 14.800 12 21 12 21Z', colors: ['#e84a6f', '#f7a1b5', '#c42d55'] },
  confetti: { path: 'M7 3h10v18H7z', colors: ['var(--accent)', 'var(--highlight)', '#f2b72c', '#3fa7a0'] },
  bubbles: { path: 'M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20', colors: ['color-mix(in srgb, var(--accent) 35%, transparent)', 'color-mix(in srgb, var(--highlight) 30%, transparent)'] },
}

const pieces = Array.from({ length: 12 }, (_, i) => i)

/** Decoration for a season. Nobody can click it, and screen readers do not know about it. */
export function Falling({ what }: { what: string }) {
  const shape = shapes[what]
  if (!shape) return null
  return (
    <div className="falling" data-what={what} aria-hidden="true">
      {pieces.map((i) => {
        const color = shape.colors[i % shape.colors.length]
        // Numbers that look random, but are the same with every visit.
        const style = {
          left: `${(i * 37 + 5) % 100}%`,
          '--size': `${10 + ((i * 7) % 5) * 4}px`,
          '--time': `${11 + ((i * 5) % 9)}s`,
          '--start': `${-((i * 13) % 20)}s`,
          '--drift': `${((i * 29) % 21) - 10}vw`,
        } as CSSProperties
        return (
          <svg key={i} viewBox="0 0 24 24" style={style} fill={what === 'snow' ? 'none' : color} stroke={what === 'snow' ? color : 'none'} strokeWidth="1.800" strokeLinecap="round">
            <path d={shape.path} />
          </svg>
        )
      })}
    </div>
  )
}
