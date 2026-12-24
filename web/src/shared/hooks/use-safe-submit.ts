import { createContext, useCallback, useContext, useEffect, useState } from 'react'
import { api, ApiError } from '../api/client'
import { useAction } from './use-action'

/** The signed-in user's ID. */
export const UserIdContext = createContext('')

// These answers mean the server handled the request and saved nothing.
const refused = [400, 403, 404, 409]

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
 * The name is a part of the key, so it never depends on the language: otherwise a request would be forgotten when
 * somebody changes it, and could be sent a second time.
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
