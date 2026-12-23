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

  return { items, error, busy, hasOlder, loadOlder: () => load(items ?? []) }
}
