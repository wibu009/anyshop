import { useEffect, useState } from 'react'
import { navigate } from './router'
import type { Front, FrontPage } from './types'

/** What the designer in the admin area sends while someone changes the look or a page. */
export interface DraftFront {
  front: Partial<Front>
  pages: FrontPage[]
}

export const isPreview = new URLSearchParams(window.location.search).has('preview') && window.parent !== window

/** In the designer, the shop shows the draft that is on the screen, before anything is saved. */
export function usePreview() {
  const [draft, setDraft] = useState<DraftFront>()
  useEffect(() => {
    if (!isPreview) return
    const receive = (e: MessageEvent<{ type?: string; draft?: DraftFront; path?: string; block?: number }>) => {
      // Only the designer of the same shop may show something here.
      if (e.origin !== window.location.origin || e.source !== window.parent) return
      if (e.data.type === 'draft' && e.data.draft) setDraft(e.data.draft)
      if (e.data.type === 'go' && e.data.path) navigate(e.data.path, true)
      if (e.data.type === 'show-block') {
        document.querySelector(`.block[data-index="${e.data.block}"]`)?.scrollIntoView({ behavior: 'smooth', block: 'center' })
      }
    }
    // A click on a block selects it in the designer.
    const select = (e: MouseEvent) => {
      const block = (e.target as Element).closest<HTMLElement>('.block')
      if (block) window.parent.postMessage({ type: 'select-block', block: Number(block.dataset.index), path: window.location.pathname }, window.location.origin)
    }
    window.addEventListener('message', receive)
    document.addEventListener('click', select, true)
    window.parent.postMessage({ type: 'ready' }, window.location.origin)
    return () => {
      window.removeEventListener('message', receive)
      document.removeEventListener('click', select, true)
    }
  }, [])
  return draft
}
