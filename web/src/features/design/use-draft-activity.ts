import { useCallback, useEffect, useState } from 'react'
import type { Step } from './wish-steps'
import { api } from '../../shared/api/client'

export interface Wish {
  id: string
  text: string
  status: 'Waiting' | 'Working' | 'Done' | 'Cancelled' | 'Declined'
  answer: string | null
  /** What it did so far. Only for the newest wish. */
  steps: Step[]
  /** An AI in the shop works on it, and not one on another computer. */
  isInShop: boolean
  /** The AI that does it, or was asked to. */
  by: string | null
  createdAt: string
  movedAt: string
}

export interface DraftActivity {
  revision: number
  isOpen: boolean
  /** The newest comes first. */
  wishes: Wish[]
}

const every = 3000

/** Asks every few seconds what happens to a draft, as long as somebody looks at it. */
export function useDraftActivity(draftId: string | undefined) {
  const [activity, setActivity] = useState<DraftActivity>()
  const reload = useCallback(async () => {
    if (draftId) setActivity(await api.get<DraftActivity>(`/design/drafts/${draftId}/activity`))
  }, [draftId])
  useEffect(() => {
    if (!draftId) return
    let timer: ReturnType<typeof setTimeout>
    let isGone = false
    const next = async () => {
      // A connection that is gone for a moment is no reason to bother anybody.
      if (!document.hidden) await reload().catch(() => undefined)
      if (!isGone) timer = setTimeout(() => void next(), every)
    }
    void next()
    return () => {
      isGone = true
      clearTimeout(timer)
    }
  }, [draftId, reload])
  return { activity, reload }
}
