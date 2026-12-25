import { useEffect, useRef, type KeyboardEvent } from 'react'

/** Even a slow scanner types faster than this between two characters. */
const pause = 300
/** Nobody types a quantity this fast, key after key. */
const fast = 80
/** In a field, fewer characters than this are what somebody typed. */
const shortest = 4

/** React only believes a change that comes as one. */
function restore(input: HTMLInputElement, value: string) {
  Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, value)
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

/**
 * A scanner is a keyboard that types a code and then Enter, wherever the focus is. After somebody tapped a product, that
 * Enter would press the button once more, and the code would be lost. This catches everything that is typed outside of a field. A topping
 * is a checkbox, and nobody can type into that.
 *
 * The field of a quantity (data-quantity) keeps the focus after somebody typed what the scale says, so a code can land in there. It is known
 * by its speed, and the field gets its quantity back.
 */
export function useScanner(onCode: (code: string) => void) {
  const handler = useRef(onCode)
  useEffect(() => {
    handler.current = onCode
  })
  useEffect(() => {
    let typed = ''
    let last = 0
    let before = ''
    const listenInField = (e: globalThis.KeyboardEvent, input: HTMLInputElement) => {
      if (e.timeStamp - last > fast) {
        typed = ''
        before = input.value
      }
      last = e.timeStamp
      if (e.key.length === 1) typed += e.key
      if (e.key !== 'Enter') return
      e.preventDefault()
      if (typed.length >= shortest) {
        e.stopPropagation()
        restore(input, before)
        handler.current(typed)
      }
      typed = ''
      // Whoever says that the quantity is done scans the next product.
      input.blur()
    }
    const listen = (e: globalThis.KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement && e.target.dataset.quantity !== undefined && !e.ctrlKey && !e.metaKey && !e.altKey) return listenInField(e, e.target)
      if ((e.target as Element).matches('input:not([type=checkbox], [type=radio]), textarea, select, [contenteditable]') || e.ctrlKey || e.metaKey || e.altKey) return
      if (e.timeStamp - last > pause) typed = ''
      last = e.timeStamp
      if (e.key.length === 1) {
        typed += e.key
        return
      }
      // Somebody who works with the keyboard presses Enter without typing before.
      if (e.key !== 'Enter' || typed.length < 3) return
      e.preventDefault()
      e.stopPropagation()
      handler.current(typed)
      typed = ''
    }
    document.addEventListener('keydown', listen, true)
    return () => document.removeEventListener('keydown', listen, true)
  }, [])
}

/** Enter in a field must never take the money. Only the button does that. */
export function keepEnter(e: KeyboardEvent<HTMLElement>) {
  if (e.key === 'Enter' && (e.target as Element).matches('input, select')) e.preventDefault()
}
