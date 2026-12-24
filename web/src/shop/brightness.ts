import { useSyncExternalStore } from 'react'
import { isDark } from './color'
import { paletteFrom } from './palette'
import type { Theme } from './types'
import { local, readStored, store } from '../shared/lib/storage'

type Brightness = 'light' | 'dark'
const key = 'anyshop.brightness'
const listeners = new Set<() => void>()

/** Nothing until a visitor chooses: a shop first looks the way its owner designed it. */
let wanted = readStored<Brightness>(local, key)

export function chooseBrightness(next: Brightness) {
  wanted = next
  store(local, key, next)
  listeners.forEach((listener) => listener())
}

const pageKey = 'anyshop.page'

/** The color of the page at the last visit, so a dark shop does not begin with a white flash. */
export function paintPage(color = readStored<string>(local, pageKey)) {
  if (!color) return
  document.documentElement.style.background = color
  store(local, pageKey, color)
}

export const useBrightness = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => void listeners.delete(listener)
    },
    () => wanted,
  )

/** The same shop at night, or by day. All colors come from its accent, so it is still the same shop, and everything can be read. */
export function withBrightness(theme: Theme, brightness: Brightness | undefined): Theme {
  if (!brightness || isDark(String(theme.page)) === (brightness === 'dark')) return theme
  return { ...theme, ...(paletteFrom(String(theme.accent), brightness) as Theme) }
}
