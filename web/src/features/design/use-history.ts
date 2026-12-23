import { useCallback, useState } from 'react'

const maxSteps = 100

/** Remembers earlier states. Quick changes of the same thing, such as moving a slider, are one step. */
export function useHistory<T>() {
  const [state, setState] = useState<{ past: T[]; now?: T; future: T[]; last?: { what: string; at: number } }>({ past: [], future: [] })

  const start = useCallback((first: T) => setState({ past: [], now: first, future: [] }), [])
  const change = useCallback(
    (what: string, edit: (now: T) => T) =>
      setState((s) => {
        if (s.now === undefined) return s
        const isSameStep = s.last?.what === what && Date.now() - s.last.at < 800
        return { past: isSameStep ? s.past : [...s.past, s.now].slice(-maxSteps), now: edit(s.now), future: [], last: { what, at: Date.now() } }
      }),
    [],
  )
  const undo = useCallback(
    () => setState((s) => (s.past.length === 0 ? s : { past: s.past.slice(0, -1), now: s.past.at(-1), future: [s.now!, ...s.future] })),
    [],
  )
  const redo = useCallback(
    () => setState((s) => (s.future.length === 0 ? s : { past: [...s.past, s.now!], now: s.future[0], future: s.future.slice(1) })),
    [],
  )
  return { now: state.now, canUndo: state.past.length > 0, canRedo: state.future.length > 0, start, change, undo, redo }
}
