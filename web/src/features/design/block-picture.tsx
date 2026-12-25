import type { ReactNode } from 'react'

const line = (x: number, y: number, width: number, strong = false) => <rect key={`${x} ${y}`} x={x} y={y} width={width} height={strong ? 4 : 2} rx={1} className={strong ? 'strong' : undefined} />
const box = (x: number, y: number, width: number, height: number, name = 'fill') => <rect key={`${x} ${y}`} x={x} y={y} width={width} height={height} rx={1.5} className={name} />
const button = (x: number, y: number) => <rect x={x} y={y} width={14} height={5} rx={2.5} className="key" />
const picture = (x: number, y: number, width: number, height: number) => (
  <g key={`${x} ${y}`}>
    {box(x, y, width, height)}
    <path d={`M${x + 2} ${y + height - 2}l${width * 0.3} ${-height * 0.42} ${width * 0.22} ${height * 0.25} ${width * 0.14} ${-height * 0.14} ${width * 0.2} ${height * 0.31}z`} className="hill" />
  </g>
)

/** What a block looks like, on 64 × 40. A person finds the shape faster than the word. */
const drawings: Record<string, ReactNode> = {
  hero: [line(6, 10, 24, true), line(6, 17, 18), line(6, 21, 20), <g key="b">{button(6, 27)}</g>, picture(36, 6, 22, 28)],
  text: [line(18, 8, 28, true), line(10, 17, 44), line(10, 22, 44), line(10, 27, 44), line(10, 32, 26)],
  picture: [picture(6, 5, 52, 30)],
  split: [picture(6, 6, 24, 28), line(35, 11, 20, true), line(35, 19, 23), line(35, 23, 20), <g key="b">{button(35, 28)}</g>],
  products: [6, 23, 40].map((x) => [box(x, 6, 15, 19), line(x, 28, 11), line(x, 32, 7, true)]),
  kinds: [[6, 5], [34, 5], [6, 21], [34, 21]].map(([x, y]) => [box(x!, y!, 24, 14), line(x! + 3, y! + 9, 11, true)]),
  gallery: [picture(6, 5, 22, 30), picture(31, 5, 13, 14), picture(47, 5, 11, 14), picture(31, 21, 27, 14)],
  points: [6, 25, 44].map((x) => [<circle key={x} cx={x + 7} cy={12} r={5} className="key" />, line(x, 22, 14, true), line(x + 1, 29, 12), line(x + 3, 33, 8)]),
  quotes: [<path key="q" d="M8 16c0-6 3-9 8-10v3c-3 1-4 3-4 5h4v7H8zM20 16c0-6 3-9 8-10v3c-3 1-4 3-4 5h4v7h-8z" className="key" />, line(34, 10, 24), line(34, 15, 24), line(34, 20, 16), <circle key="f" cx={12} cy={31} r={3.500} className="hill" />, line(18, 30, 16, true)],
  questions: [6, 15, 24, 33].map((y) => [line(8, y, 30 - (y % 4) * 3, true), <path key={y} d={`M52 ${y + 0.5}l2.500 2.500 2.500-2.500`} className="stroke" />]),
  video: [box(6, 5, 52, 30), <circle key="c" cx={32} cy={20} r={8} className="key" />, <path key="p" d="M30 16l6 4-6 4z" className="paper" />],
  call: [box(6, 6, 52, 28), line(18, 13, 28, true), line(22, 20, 20), <g key="b">{button(25, 25)}</g>],
  ticker: [box(0, 14, 64, 12), ...[-4, 16, 36, 56].map((x) => line(x, 18, 14, true))],
  collage: [<circle key="c" cx={44} cy={17} r={12} className="fill" />, <path key="s" d="M50 22l2 5 5 .5-4 3.500 1.500 5-4.500-3-4.500 3 1.500-5-4-3.500 5-.5z" className="key" />, <g key="w" transform="rotate(-6 16 16)">{line(6, 11, 24, true)}{line(6, 18, 17, true)}</g>, picture(12, 25, 16, 11)],
  spots: [picture(6, 5, 52, 30), ...[[20, 14], [40, 24], [46, 12]].map(([x, y]) => <g key={x}><circle cx={x} cy={y} r={3.500} className="paper" /><circle cx={x} cy={y} r={1.800} className="key" /></g>)],
  compare: [box(6, 5, 26, 30), box(32, 5, 26, 30, 'hill'), <path key="l" d="M32 3v34" className="stroke" />, <circle key="c" cx={32} cy={20} r={4} className="key" />],
  countdown: [6, 20, 34, 48].map((x) => [box(x, 10, 11, 14), line(x + 3, 15, 5, true), line(x + 2, 28, 7)]),
  prices: [8, 16, 24, 32].map((y) => [line(6, y - 1, 16, true), <path key={y} d={`M26 ${y + 2}h20`} className="dots" />, line(49, y - 1, 9, true)]),
  steps: [<path key="l" d="M12 12h40" className="stroke" />, ...[6, 27, 48].map((x) => [<circle key={x} cx={x + 5} cy={12} r={5} className="key" />, line(x - 2, 22, 14, true), line(x - 1, 29, 12)])],
  word: [<path key="t" d="M9 30 18 9h4l9 21h-5l-2-5h-8l-2 5zM17.500 21h5L20 14.500zM44 15a7.500 7.500 0 1 0 0 15 6.500 6.500 0 0 0 5-2v2h4.500V15H49v2a6.500 6.500 0 0 0-5-2m.700 4a3.500 3.500 0 1 1 0 7 3.500 3.500 0 0 1 0-7" className="key" fillRule="evenodd" />],
  contact: [line(6, 8, 18, true), line(6, 17, 22), line(6, 22, 18), line(6, 30, 14, true), box(34, 5, 24, 30), <path key="p" d="M46 13a5 5 0 0 1 5 5c0 4-5 9-5 9s-5-5-5-9a5 5 0 0 1 5-5" className="key" />],
  divider: [line(10, 8, 44), line(10, 12, 30), <path key="w" d="M4 21q4-5 8 0t8 0 8 0 8 0 8 0 8 0 8 0" className="stroke" />, line(10, 29, 44), line(10, 33, 30)],
}

export const BlockPicture = ({ type }: { type: string }) => (
  <svg className="block-picture" viewBox="0 0 64 40" aria-hidden="true">
    {drawings[type] ?? drawings.text}
  </svg>
)

/** A page from far away: its blocks, one below the other. */
export const PagePicture = ({ types }: { types: string[] }) => (
  <span className="page-picture" aria-hidden="true">
    {types.slice(0, 4).map((type, i) => (
      <BlockPicture key={i} type={type} />
    ))}
  </span>
)

/** What people look for, and not what a programmer calls it. A new kind of block shows up in the last group by itself. */
export const blockGroups = (names: { selling: string; telling: string; showing: string; helping: string }) =>
  [
    [names.selling, ['hero', 'products', 'kinds', 'call', 'countdown', 'spots', 'prices']],
    [names.telling, ['text', 'split', 'points', 'steps', 'quotes']],
    [names.showing, ['picture', 'gallery', 'video', 'collage', 'compare', 'word', 'ticker']],
    [names.helping, ['questions', 'contact', 'divider']],
  ] as [string, string[]][]
