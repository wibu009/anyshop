import { createElement, Fragment, type ReactNode } from 'react'

type Plain = string | number | null | undefined | false

let words: Record<string, string> = {}

export const setWords = (next: Record<string, string>) => void (words = next)

/**
 * A text in the language of the person who reads it. The English text is the key, so the code stays readable, and a text
 * without a translation is still shown. Whole sentences only: {name} marks a place, because other languages have
 * another order of words. A word with two meanings gets a mark that nobody sees, such as 'Open#state'.
 */
export function t(text: string, values?: Record<string, Plain>): string
export function t(text: string, values: Record<string, ReactNode>): ReactNode
export function t(text: string, values?: Record<string, ReactNode>): ReactNode {
  const translated = words[text] ?? text.replace(/#[a-z]+$/, '')
  if (!values) return translated
  const parts = translated.split(/\{(\w+)\}/).map((part, i) => (i % 2 === 0 ? part : part in values ? values[part] : `{${part}}`))
  if (parts.every((part) => part === null || part === undefined || typeof part !== 'object')) return parts.map((part) => (typeof part === 'boolean' ? '' : part)).join('')
  return createElement(Fragment, null, ...parts)
}
