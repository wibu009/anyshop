import { useEffect } from 'react'

/**
 * Asks again and again, but only after the last answer, so a slow connection never piles up requests. It rests while nobody
 * looks at the page.
 */
export function usePolling(load: () => Promise<void>, pause: number, isOn = true) {
  useEffect(() => {
    if (!isOn) return
    let timer: ReturnType<typeof setTimeout>
    let isOver = false
    const next = async () => {
      if (document.visibilityState === 'visible') await load()
      if (!isOver) timer = setTimeout(() => void next(), pause)
    }
    timer = setTimeout(() => void next(), pause)
    return () => {
      isOver = true
      clearTimeout(timer)
    }
  }, [load, pause, isOn])
}
