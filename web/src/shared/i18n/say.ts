import { t } from './t'

interface Pattern {
  fits: RegExp
  /** For texts with quotes that never end, where keeping names together makes no sense and takes long. */
  plain: RegExp
  to: string
}

let exact: Record<string, string> = {}
let whole: Pattern[] = []
let parts: Pattern[] = []

/** Longer texts were written by people. */
const longest = 600

/** Anything, but a name in quotes stays in one piece, whatever is in it. */
const hole = '((?:“[^”]*”|[^“])+?)'
const lists = [[/, (?![^“]*”)/, ', '], [/ and (?![^“]*”)/, 'and']] as const

const escape = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, String.raw`\$&`)
const pattern = (from: string, between: string) => new RegExp(`^${from.replace(/^~/, '').split(/(\{\d+\})/).map((part, i) => (i % 2 ? between : escape(part))).join('')}$`)
const literal = (text: string) => text.replace(/\{\d+\}/g, '').length

/**
 * The files `*.server.json` have the texts of the server with {0} for whatever changes.
 * - {0} in a translation stays exactly as it is, because it can be a name that somebody typed.
 * - {=0} is a text of AnyShop itself, such as the label of a field, and is translated, too.
 * - A key that begins with ~ is only a part of another text. Alone, it says too little to be recognized.
 */
export function setServerWords(words: Record<string, string>) {
  const patterns = Object.entries(words)
    .filter(([from]) => from.includes('{0}'))
    // The one that says the most comes first.
    .toSorted(([a], [b]) => literal(b) - literal(a))
    .map(([from, to]) => ({
      isPart: from.startsWith('~'),
      fits: pattern(from, hole),
      plain: pattern(from, '([^]+?)'),
      to,
    }))
  exact = Object.fromEntries(Object.entries(words).map(([from, to]) => [from.replace(/^~/, ''), to]))
  whole = patterns.filter((p) => !p.isPart)
  parts = patterns
}

function find(text: string, patterns: Pattern[]): string | undefined {
  const hasNames = text.includes('“') && text.split('“').length === text.split('”').length
  for (const { fits, plain, to } of patterns) {
    const holes = (hasNames ? fits : plain).exec(text)
    if (holes) return to.replace(/\{(=?)(\d+)\}/g, (_, isOwn: string, i: string) => (isOwn ? sayPart(holes[Number(i) + 1]!) : holes[Number(i) + 1]!))
  }
  return undefined
}

function known(text: string) {
  if (Object.hasOwn(exact, text)) return exact[text]
  const own = t(text)
  return own === text ? undefined : own
}

/** A part can be a list, such as the days of a rule. */
function sayPart(text: string): string {
  const own = known(text)
  if (own !== undefined) return own
  // A list first, or a pattern such as "{0} to {1}" would swallow all of it. Names, days and numbers stay as they are.
  for (const [between, instead] of lists) {
    const items = text.split(between)
    if (items.length < 2) continue
    const each = items.map(sayPart)
    if (items.every((item, i) => each[i] !== item || !/^\p{Ll}/u.test(item))) return each.join(instead === 'and' ? ` ${t('and')} ` : instead)
  }
  const said = find(text, parts)
  if (said !== undefined) return said
  if (text.endsWith('.')) return `${sayPart(text.slice(0, -1))}.`
  for (const [between, instead] of lists) {
    const items = text.split(between)
    if (items.length > 1) return items.map(sayPart).join(instead === 'and' ? ` ${t('and')} ` : instead)
  }
  return text
}

/** Translates a text only if it is one of AnyShop, word by word. For places where people write as well. */
export function sayExactly(text: string): string
export function sayExactly(text: string | null | undefined): string | undefined
export function sayExactly(text: string | null | undefined): string | undefined {
  return text ? (known(text) ?? text) : (text ?? undefined)
}

/**
 * Translates a text that the server wrote, such as an error, a name of a setting, or a line of the audit log. The server
 * always writes English, because AIs read it too and because many of these texts are kept for years. What nobody
 * translated stays as it is, and so do the names inside a text.
 */
export function say(text: string): string
export function say(text: string | null | undefined): string | undefined
export function say(text: string | null | undefined): string | undefined {
  if (!text || !whole.length) return text ?? undefined
  const said = known(text)
  if (said !== undefined) return said
  if (text.length > longest) return text
  // Several mistakes at once arrive as several sentences.
  const sentences = text.split(/(?<=[.!?]) (?=[A-Z"“])/)
  const each = sentences.length > 1 ? sentences.map((sentence) => say(sentence)) : []
  if (each.length > 0 && each.every((sentence, i) => sentence !== sentences[i])) return each.join(' ')
  const found = find(text, whole)
  if (found !== undefined) return found
  if (text.endsWith('.')) {
    const bare = find(text.slice(0, -1), whole)
    if (bare !== undefined) return `${bare}.`
  }
  return each.length > 0 ? each.join(' ') : text
}

/** A description such as "Text; Title: Hello; Width: Wide". Only the names are of AnyShop. What stands after them can be typed by people. */
export function sayLabels(text: string | null | undefined): string | undefined {
  if (!text) return text ?? undefined
  const said = known(text)
  if (said !== undefined) return said
  return text
    .split('; ')
    .map((part, i) => {
      const at = part.indexOf(': ')
      const label = at < 0 ? (i === 0 ? known(part) : undefined) : known(part.slice(0, at))
      return label === undefined ? part : at < 0 ? label : `${label}${part.slice(at)}`
    })
    .join('; ')
}
