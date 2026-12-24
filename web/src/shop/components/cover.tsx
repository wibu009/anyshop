import type { CSSProperties, ReactNode } from 'react'

/** The same name always gives the same number, so a cover never changes. */
function hash(text: string) {
  let value = 2166136261
  for (const letter of text) value = Math.imul(value ^ letter.codePointAt(0)!, 16777619)
  return value >>> 0
}

/** Drawings for a sheet of 120 by 160. They use the colors a (ground), b (shape) and c (light). */
const drawings: ((n: number) => ReactNode)[] = [
  // A sun over water
  (n) => (
    <>
      <circle cx={34 + (n % 52)} cy="106" r="38" className="b" />
      {[0, 1, 2, 3].map((i) => (
        <rect key={i} x="0" y={112 + i * 13} width="120" height={7 - i} className="a" />
      ))}
    </>
  ),
  // Arches
  (n) => [58, 44, 30, 16].map((r, i) => <circle key={r} cx={n % 2 ? 0 : 120} cy="160" r={r * 1.7} className={i % 2 ? 'a' : 'b'} />),
  // Spines on a shelf
  (n) =>
    [0, 1, 2, 3, 4, 5].map((i) => {
      const height = 40 + ((n >>> (i * 3)) % 46)
      return <rect key={i} x={6 + i * 18.5} y={160 - height} width="15" height={height} className={['b', 'c', 'd'][(n + i) % 3]} />
    }),
  // Hills
  (n) => (
    <>
      <circle cx={88 - (n % 40)} cy="72" r="13" className="c" />
      <path d="M0 122 Q30 84 62 116 T120 104 V160 H0Z" className="b" />
      <path d="M0 144 Q38 116 72 140 T120 132 V160 H0Z" className="d" />
    </>
  ),
  // Folded paper
  (n) => (
    <>
      <path d={`M0 ${96 + (n % 22)} L120 58 V160 H0Z`} className="b" />
      <path d={`M0 ${96 + (n % 22)} L78 160 H0Z`} className="d" />
    </>
  ),
  // A window of shapes
  (n) =>
    [0, 1, 2, 3, 4, 5].map((i) => {
      const [x, y, kind] = [(i % 3) * 36 + 24, Math.floor(i / 3) * 36 + 104, (n >>> (i * 2)) % 4]
      const color = ['b', 'c', 'd'][(n + i * 5) % 3]
      return kind === 0 ? <circle key={i} cx={x} cy={y} r="16" className={color} />
        : kind === 1 ? <rect key={i} x={x - 16} y={y - 16} width="32" height="32" className={color} />
        : kind === 2 ? <path key={i} d={`M${x - 16} ${y + 16} a32 32 0 0 1 32 -32 v32Z`} className={color} />
        : <path key={i} d={`M${x - 16} ${y - 16} h32 l-32 32Z`} className={color} />
    }),
  // Waves
  () => [0, 1, 2, 3, 4].map((i) => <path key={i} d={`M-10 ${94 + i * 15} q17 -13 34 0 t34 0 t34 0 t34 0`} className="stroke" />),
  // One large leaf
  (n) => (
    <g transform={`rotate(${(n % 50) - 25} 60 118)`}>
      <path d="M60 172 C8 136 26 84 60 66 C94 84 112 136 60 172Z" className="b" />
      <path d="M60 172 V82 M60 146 L36 126 M60 146 L84 126 M60 122 L42 106 M60 122 L78 106" className="stroke" />
    </g>
  ),
]

const turns = [0, 28, -34, 62, 150, 196, -70, 110]
const tones = ['deep', 'soft', 'bright']

/** A product without a picture gets a cover of its own, in colors that fit the accent of the shop. */
export function Cover({ name, kind }: { name: string; kind?: string }) {
  const n = hash(name)
  const style = { '--turn': `${turns[(n >>> 7) % turns.length]}` } as CSSProperties
  return (
    <span className="picture cover" data-tone={tones[(n >>> 3) % tones.length]} data-length={name.length > 34 ? 'long' : name.length > 14 ? 'normal' : 'short'} style={style} aria-hidden="true">
      <svg viewBox="0 0 120 160" preserveAspectRatio="xMidYMax slice">
        {drawings[n % drawings.length]!(n >>> 5)}
      </svg>
      <span className="cover-name">{name}</span>
      {kind && <span className="cover-kind">{kind}</span>}
    </span>
  )
}
