import type { Change } from './types'
import { language } from '../../shared/i18n/language'

/** What a program reads, and no visitor. */
const codes = new Set(
  'type key kind link link2 icon layout height width background space sort columns align titleStyle edge enter device what shape font tone show side ratio speed size fill trackingMode color color2'.split(' '),
)

function translate(value: unknown, words: Record<string, string>): unknown {
  if (typeof value === 'string') return words[value] ?? value
  if (Array.isArray(value)) return value.map((item) => translate(item, words))
  if (value === null || typeof value !== 'object') return value
  return Object.fromEntries(Object.entries(value).map(([key, part]) => [key, codes.has(key) ? part : translate(part, words)]))
}

const files = import.meta.glob<Record<string, string>>('../../shared/i18n/*.starter.json', { import: 'default' })

/**
 * Ready shops and pages come with sample texts in English. Whoever begins with one gets them in the own language, and they
 * are the texts of the shop from then on. A text that somebody has changed is not in the list, so it stays.
 */
export async function inMyLanguage<T>(value: T): Promise<T> {
  const load = files[`../../shared/i18n/${language}.starter.json`]
  return load ? (translate(value, await load()) as T) : value
}

/** The looks have names of fonts and colors, and nothing to read. */
export const starterChanges = async (changes: Change[]) => Promise.all(changes.map(async (c) => (c.section === 'theme' || c.value === null ? c : { ...c, value: await inMyLanguage(c.value) })))
