import { useSyncExternalStore } from 'react'
import { local, store } from '../shared/lib/storage'

/** How one person likes to see the admin area, on this device. */
export interface Display {
  scheme: 'auto' | 'light' | 'dark'
  density: 'roomy' | 'dense'
  accent: string
  size: string
}

export const accents = ['calm', 'cobalt', 'pine', 'brick', 'plum']

const key = 'anyshop.display'
const standard: Display = { scheme: 'auto', density: 'roomy', accent: 'calm', size: '16' }
const listeners = new Set<() => void>()

function read(): Display {
  try {
    const saved = { ...standard, ...(JSON.parse(localStorage.getItem(key) ?? '{}') as Partial<Display>) }
    // A color that this version does not have any more.
    return accents.includes(saved.accent) ? saved : { ...saved, accent: 'calm' }
  } catch {
    return standard
  }
}

let display = read()

function apply() {
  const root = document.documentElement
  root.dataset.scheme = display.scheme
  root.dataset.density = display.density
  root.dataset.accent = display.accent
  root.style.fontSize = `${display.size}px`
}

export function changeDisplay(change: Partial<Display>) {
  display = { ...display, ...change }
  store(local, key, display)
  apply()
  listeners.forEach((listener) => listener())
}

export const useDisplay = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => void listeners.delete(listener)
    },
    () => display,
  )

apply()
