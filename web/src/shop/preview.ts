import { useEffect, useState } from 'react'
import { startOverlay } from './edit-overlay'
import { navigate } from './router'
import type { Front, FrontPage } from './types'

/** What the designer in the admin area sends while someone changes the look or a page. */
export interface DraftFront {
  front: Partial<Front>
  pages: FrontPage[]
}

export const isPreview = new URLSearchParams(window.location.search).has('preview') && window.parent !== window

/** Marks a text that can be changed right on the page. Visitors get nothing of it. */
export const editable = (field: string) => (isPreview ? { 'data-text': field } : {})

/** In the designer, the shop shows the draft that is on the screen, before anything is saved. */
export function usePreview() {
  const [draft, setDraft] = useState<DraftFront>()
  useEffect(() => {
    if (!isPreview) return
    const send = (message: object) => window.parent.postMessage({ ...message, path: window.location.pathname }, window.location.origin)
    const overlay = startOverlay(send)
    const receive = (e: MessageEvent<{ type?: string; draft?: DraftFront; path?: string; block?: number | null; names?: Record<string, string>; isFull?: boolean }>) => {
      // Only the designer of the same shop may show something here.
      if (e.origin !== window.location.origin || e.source !== window.parent) return
      if (e.data.type === 'draft' && e.data.draft) setDraft(e.data.draft)
      if (e.data.type === 'go' && e.data.path) navigate(e.data.path, true)
      if (e.data.type === 'names' && e.data.names) overlay.names(e.data.names, e.data.isFull ?? false)
      // A block that was just added is on the page a moment later.
      if (e.data.type === 'show-block') setTimeout(() => overlay.choose(e.data.block ?? undefined), 30)
    }
    // Pieces of a canvas can be dragged. Only the designer decides what that means for the draft.
    const grab = (e: PointerEvent) => {
      const target = e.target as HTMLElement
      if (target.isContentEditable) return
      const piece = target.closest<HTMLElement>('[data-item]')
      const canvas = piece?.closest<HTMLElement>('[data-canvas]')
      const block = canvas?.closest<HTMLElement>('.block')
      if (!piece || !canvas || !block || e.button !== 0) return
      e.preventDefault()
      const isWidth = target.closest('[data-handle]') !== null
      const box = canvas.getBoundingClientRect()
      const [left, top, width] = [piece.style.left, piece.style.top, piece.style.width].map(parseFloat) as [number, number, number]
      const half = (value: number, min: number, max: number) => Math.min(max, Math.max(min, Math.round(value * 2) / 2))
      // A part of every piece stays on the canvas, so nobody loses one. The points on a picture have no width and stay on it.
      const isPoint = !piece.style.width
      const [least, most] = isPoint ? [0, 100] : [Math.max(-20, 6 - width), 94]
      let moved: Record<string, number> | undefined
      const move = (m: PointerEvent) => {
        const [x, y] = [((m.clientX - e.clientX) / box.width) * 100, ((m.clientY - e.clientY) / box.height) * 100]
        if (!moved && Math.hypot(m.clientX - e.clientX, m.clientY - e.clientY) < 4) return
        moved = isWidth ? { width: half(width + x, 4, 120) } : { x: half(left + x, least, most), y: half(top + y, isPoint ? 0 : -10, most) }
        if (moved.width !== undefined) piece.style.width = `${moved.width}%`
        else Object.assign(piece.style, { left: `${moved.x}%`, top: `${moved.y}%` })
      }
      const drop = () => {
        window.removeEventListener('pointermove', move)
        window.removeEventListener('pointerup', drop)
        window.removeEventListener('pointercancel', drop)
        if (!moved) return
        // The click that ends the drag must not follow a link.
        const stop = (c: MouseEvent) => (c.preventDefault(), c.stopPropagation())
        window.addEventListener('click', stop, { capture: true, once: true })
        setTimeout(() => window.removeEventListener('click', stop, true))
        send({ type: 'move-item', block: Number(block.dataset.index), item: Number(piece.dataset.item), change: moved })
      }
      window.addEventListener('pointermove', move)
      window.addEventListener('pointerup', drop)
      window.addEventListener('pointercancel', drop)
    }
    window.addEventListener('message', receive)
    document.addEventListener('pointerdown', grab)
    window.parent.postMessage({ type: 'ready' }, window.location.origin)
    return () => {
      window.removeEventListener('message', receive)
      overlay.stop()
      document.removeEventListener('pointerdown', grab)
    }
  }, [])
  return draft
}
