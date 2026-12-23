import { useSyncExternalStore } from 'react'

/** How one person likes to see the admin area, on this device. */
export interface Display {
  scheme: 'auto' | 'light' | 'dark'
  density: 'roomy' | 'dense'
  accent: string
  size: string
}

export const accents = { cobalt: '#2447b5', pine: '#0b6646', brick: '#a5321f', plum: '#7b2a72', ink: '#2b303b' }

const key = 'anyshop.display'
const standard: Display = { scheme: 'auto', density: 'roomy', accent: 'cobalt', size: '16' }
const listeners = new Set<() => void>()

function read(): Display {
  try {
    return { ...standard, ...(JSON.parse(localStorage.getItem(key) ?? '{}') as Partial<Display>) }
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
  localStorage.setItem(key, JSON.stringify(display))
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
