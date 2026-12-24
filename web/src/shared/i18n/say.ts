import { t } from './t'

let exact: Record<string, string> = {}
let patterns: { fits: RegExp; to: string }[] = []

const escape = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, String.raw`\$&`)

export function setServerWords(words: Record<string, string>) {
  exact = words
  patterns = Object.entries(words)
    .filter(([from]) => from.includes('{0}'))
    // The one that says the most comes first: "{0} is required." fits more texts than "The {0} is required."
    .toSorted(([a], [b]) => b.replace(/\{\d+\}/g, '').length - a.replace(/\{\d+\}/g, '').length)
    .map(([from, to]) => ({ fits: new RegExp(`^${from.split(/(\{\d+\})/).map((part, i) => (i % 2 ? '([^]+?)' : escape(part))).join('')}$`), to }))
}

/** A hole can be a sentence of its own, such as the label of a field, or a list. */
function fill(text: string): string {
  const said = say(text)
  if (said !== text) return said
  const parts = text.split(', ')
  if (parts.length > 1) return parts.map(fill).join(', ')
  return text.split(' and ').map((part) => say(part)).join(` ${t('and')} `)
}

/**
 * Translates a text that the server wrote, such as an error, a name of a setting, or a line of the audit log. The server
 * always writes English, because AIs read it too and because many of these texts are kept for years. What nobody
 * translated stays as it is, and so does everything that people typed.
 */
export function say(text: string): string
export function say(text: string | null | undefined): string | undefined
export function say(text: string | null | undefined): string | undefined {
  if (!text || !patterns.length) return text ?? undefined
  const known = exact[text]
  if (known !== undefined) return known
  const own = t(text)
  if (own !== text) return own
  for (const { fits, to } of patterns) {
    const holes = fits.exec(text)
    if (holes) return to.replace(/\{(\d+)\}/g, (_, i: string) => fill(holes[Number(i) + 1]!))
  }
  if (text.endsWith('.') && !text.endsWith('..')) {
    const said = say(text.slice(0, -1))
    if (said !== text.slice(0, -1)) return `${said}.`
  }
  // Several mistakes at once arrive as several sentences.
  const sentences = text.split(/(?<=[.!?]) (?=[A-Z"“])/)
  return sentences.length > 1 ? sentences.map((sentence) => say(sentence)).join(' ') : text
}
