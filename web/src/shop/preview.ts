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
    // Pieces of a canvas can be dragged. Only the designer decides what that means for the draft.
    const grab = (e: PointerEvent) => {
      const target = e.target as Element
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
        window.parent.postMessage({ type: 'move-item', block: Number(block.dataset.index), item: Number(piece.dataset.item), change: moved, path: window.location.pathname }, window.location.origin)
      }
      window.addEventListener('pointermove', move)
      window.addEventListener('pointerup', drop)
      window.addEventListener('pointercancel', drop)
    }
    window.addEventListener('message', receive)
    document.addEventListener('pointerdown', grab)
    document.addEventListener('click', select, true)
    window.parent.postMessage({ type: 'ready' }, window.location.origin)
    return () => {
      window.removeEventListener('message', receive)
      document.removeEventListener('click', select, true)
      document.removeEventListener('pointerdown', grab)
    }
  }, [])
  return draft
}
