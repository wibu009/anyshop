import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api/client'
import { useAction } from './use-action'

/** Loads a newest-first list page by page. The server sends 100 items per page. */
export function usePages<T>(path: string, cursor: (item: T) => string | number) {
  const [items, setItems] = useState<T[]>()
  const [hasOlder, setHasOlder] = useState(false)
  const { busy, error, run } = useAction()
  const cursorOf = useRef(cursor)

  const load = useCallback(
    (shown: T[]) =>
      run(async () => {
        const last = shown.at(-1)
        const page = await api.get<T[]>(last ? `${path}${path.includes('?') ? '&' : '?'}before=${cursorOf.current(last)}` : path)
        setItems([...shown, ...page])
        setHasOlder(page.length === 100)
      }),
    [path, run],
  )

  useEffect(() => {
    void load([])
  }, [load])

  /** Looks for news in the background. What is on the screen stays until the answer is there, also if there is none. */
  const refresh = useCallback(async () => {
    const page = await api.get<T[]>(path).catch(() => undefined)
    if (!page) return
    const ids = new Set(page.map(cursorOf.current))
    const last = page.at(-1)
    setItems((shown) => {
      const from = last ? (shown ?? []).findIndex((item) => cursorOf.current(item) === cursorOf.current(last)) : -1
      // Older pages stay, but what left the first page is gone.
      const older = page.length === 100 && from >= 0 ? shown!.slice(from + 1).filter((item) => !ids.has(cursorOf.current(item))) : []
      return [...page, ...older]
    })
  }, [path])

  return { items, error, busy, hasOlder, loadOlder: () => load(items ?? []), refresh }
}
