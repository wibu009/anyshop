import { useEffect, useRef, type KeyboardEvent } from 'react'

/** Even a slow scanner types faster than this between two characters. */
const pause = 300

/**
 * A scanner is a keyboard that types a code and then Enter, wherever the focus is. After somebody tapped a product, that
 * Enter would press the button once more, and the code would be lost. This catches everything that is typed outside of a field. A topping
 * is a checkbox, and nobody can type into that.
 */
export function useScanner(onCode: (code: string) => void) {
  const handler = useRef(onCode)
  useEffect(() => {
    handler.current = onCode
  })
  useEffect(() => {
    let typed = ''
    let last = 0
    const listen = (e: globalThis.KeyboardEvent) => {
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
