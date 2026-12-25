import { useSyncExternalStore } from 'react'
import { readStored, session, store } from '../shared/lib/storage'

// The code goes from the cart to the checkout, and is gone with the tab.
const key = 'anyshop.code'
const listeners = new Set<() => void>()
let code = readStored<string>(session, key) ?? ''

export function setCode(next: string) {
  code = next
  store(session, key, next || undefined)
  listeners.forEach((listener) => listener())
}

export const useCode = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => void listeners.delete(listener)
    },
    () => code,
  )
