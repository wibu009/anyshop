import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import { api, ApiError } from './api'

export function useLoad<T>(path: string) {
  const [data, setData] = useState<T>()
  const [error, setError] = useState<unknown>()
  const latest = useRef(0)

  const reload = useCallback(async () => {
    const turn = ++latest.current
    try {
      const result = await api.get<T>(path)
      if (turn !== latest.current) return
      setData(result)
      setError(undefined)
    } catch (e) {
      if (turn === latest.current) setError(e)
    }
  }, [path])

  useEffect(() => {
    void reload()
  }, [reload])

  return { data, error, reload }
}

/** Runs one action at a time and keeps its error for display. */
export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const running = useRef(false)

  const run = useCallback(async (work: () => Promise<void>) => {
    if (running.current) return
    running.current = true
    setBusy(true)
    setError(undefined)
    try {
      await work()
    } catch (e) {
      setError(e)
    } finally {
      running.current = false
      setBusy(false)
    }
  }, [])

  return { busy, error, run, setError }
}

/** Loads a newest-first list page by page. The server sends 100 items per page. */
export function usePages<T extends { id: string | number }>(path: string) {
  const [items, setItems] = useState<T[]>()
  const [hasOlder, setHasOlder] = useState(false)
  const { busy, error, run } = useAction()

  const load = useCallback(
    (shown: T[]) =>
      run(async () => {
        const last = shown.at(-1)
        const page = await api.get<T[]>(last ? `${path}?before=${last.id}` : path)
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

/** The signed-in user's ID. */
export const UserIdContext = createContext('')

// These answers mean the server handled the request and saved nothing.
const refused = [400, 404, 409]

// Requests this tab is still waiting for, and the hooks that show them.
const running = new Set<string>()
const watchers = new Set<() => void>()

function setRunning(key: string, isRunning: boolean) {
  if (isRunning) running.add(key)
  else running.delete(key)
  watchers.forEach((update) => update())
}

function useStoredRequests(prefix: string) {
  const read = useCallback(() => Object.keys(localStorage).filter((key) => key.startsWith(prefix)).sort(), [prefix])
  const [keys, setKeys] = useState(read)
  useEffect(() => {
    const update = () => setKeys(read())
    update()
    watchers.add(update)
    return () => void watchers.delete(update)
  }, [read])
  return keys
}

/**
 * Sends a request that moves money or stock. It carries its own ID and is kept in the browser until the
 * server gives a clear answer, so repeating it after a lost connection or a reload cannot record it twice.
 * Every request has its own entry, so another tab, page or account never overwrites or clears it.
 */
export function useSafeSubmit<TBody extends object, TResult>(name: string, path: string) {
  const prefix = `anyshop.unanswered.${useContext(UserIdContext)}.${name}.`
  const keys = useStoredRequests(prefix)
  const { busy, error, run, setError } = useAction()
  const unanswered = keys.filter((key) => !running.has(key))
  const oldest = unanswered[0]

  const send = (key: string, body: string, onDone: (result: TResult) => void) =>
    run(async () => {
      localStorage.setItem(key, body)
      setRunning(key, true)
      try {
        const result = await api.post<TResult>(path, JSON.parse(body))
        localStorage.removeItem(key)
        onDone(result)
      } catch (e) {
        if (e instanceof ApiError && refused.includes(e.status)) localStorage.removeItem(key)
        throw e
      } finally {
        setRunning(key, false)
      }
    })

  return {
    // Also true when this page was left and opened again while its request is still on the way.
    busy: busy || keys.length > unanswered.length,
    error,
    unanswered: unanswered.length > 0 && !busy,
    submit: (body: TBody, onDone: (result: TResult) => void) => {
      const id = crypto.randomUUID()
      return send(prefix + id, JSON.stringify({ id, ...body }), onDone)
    },
    retry: async (onDone: (result: TResult) => void) => {
      const body = oldest && localStorage.getItem(oldest)
      // Another tab may have settled it already.
      if (body) await send(oldest, body, onDone)
      else watchers.forEach((update) => update())
    },
    discard: () => {
      if (oldest) localStorage.removeItem(oldest)
      watchers.forEach((update) => update())
      setError(undefined)
    },
  }
}
