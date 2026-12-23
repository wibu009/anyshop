import { useCallback, useEffect, useRef, useState } from 'react'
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

// These answers mean the server handled the request and saved nothing.
const refused = [400, 404, 409]

/**
 * Sends a request that moves money or stock. It carries its own ID and is kept in the browser until the
 * server gives a clear answer, so repeating it after a lost connection or a reload cannot record it twice.
 */
export function useSafeSubmit<TBody extends object, TResult>(name: string, path: string) {
  const key = `anyshop.unanswered.${name}`
  const [unanswered, setUnanswered] = useState(() => localStorage.getItem(key))
  const { busy, error, run, setError } = useAction()

  const send = (body: string, onDone: (result: TResult) => void) =>
    run(async () => {
      localStorage.setItem(key, body)
      try {
        const result = await api.post<TResult>(path, JSON.parse(body))
        localStorage.removeItem(key)
        setUnanswered(null)
        onDone(result)
      } catch (e) {
        if (e instanceof ApiError && refused.includes(e.status)) {
          localStorage.removeItem(key)
          setUnanswered(null)
        } else {
          setUnanswered(body)
        }
        throw e
      }
    })

  return {
    busy,
    error,
    unanswered: unanswered !== null && !busy,
    submit: (body: TBody, onDone: (result: TResult) => void) =>
      send(JSON.stringify({ id: crypto.randomUUID(), ...body }), onDone),
    retry: (onDone: (result: TResult) => void) => (unanswered ? send(unanswered, onDone) : Promise.resolve()),
    discard: () => {
      localStorage.removeItem(key)
      setUnanswered(null)
      setError(undefined)
    },
  }
}
