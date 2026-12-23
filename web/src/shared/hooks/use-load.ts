import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api/client'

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
