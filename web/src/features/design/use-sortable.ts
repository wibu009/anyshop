import { useEffect, useRef, useState, type PointerEvent as Press } from 'react'

/** Drags the rows of a list with a mouse or a finger. The buttons for the keyboard are next to it. */
export function useSortable(items: readonly unknown[], onMove: (from: number, to: number) => void) {
  const list = useRef<HTMLOListElement>(null)
  const [drag, setDrag] = useState<{ from: number; to: number; by: number }>()
  const stop = useRef<() => void>(undefined)
  // Somebody else changed the list. The place in the hand is another one now.
  useEffect(() => () => stop.current?.(), [items])
  const grab = (from: number) => (e: Press) => {
    if (e.button !== 0) return
    e.preventDefault()
    const rows = [...list.current!.children].map((row) => row.getBoundingClientRect())
    const [start, height] = [e.clientY, rows[from]!.height]
    const panel = list.current!.closest<HTMLElement>('.studio-panel')
    const scrolled = panel?.scrollTop ?? 0
    // Otherwise the preview gets the end of the drag if the pointer is over it.
    const grip = e.currentTarget as HTMLElement
    grip.setPointerCapture(e.pointerId)
    let to = from
    let last = e.clientY
    const follow = () => {
      const by = last - start + (panel?.scrollTop ?? 0) - scrolled
      const middle = rows[from]!.top + height / 2 + by
      to = rows.filter((row, i) => (i < from ? middle > row.top + row.height / 2 : i > from && middle > row.top + row.height / 2)).length
      setDrag({ from, to, by })
    }
    const move = (m: PointerEvent) => {
      if (m.pointerId !== e.pointerId) return
      last = m.clientY
      follow()
    }
    // A long list moves along while the row is near one end of the panel.
    const scroll = setInterval(() => {
      if (!panel) return
      const { top, bottom } = panel.getBoundingClientRect()
      const step = last < top + 40 ? -8 : last > bottom - 40 ? 8 : 0
      const before = panel.scrollTop
      // The list itself does not get longer.
      if (step !== 0 && (step < 0 || list.current!.getBoundingClientRect().bottom > bottom - 40)) panel.scrollTop += step
      if (panel.scrollTop !== before) follow()
    }, 16)
    const end = (isDropped: boolean) => {
      clearInterval(scroll)
      grip.removeEventListener('pointermove', move)
      grip.removeEventListener('pointerup', drop)
      grip.removeEventListener('pointercancel', cancel)
      stop.current = undefined
      setDrag(undefined)
      if (isDropped && to !== from) onMove(from, to)
    }
    const drop = (u: PointerEvent) => u.pointerId === e.pointerId && end(true)
    const cancel = () => end(false)
    stop.current = cancel
    grip.addEventListener('pointermove', move)
    grip.addEventListener('pointerup', drop)
    grip.addEventListener('pointercancel', cancel)
  }
  /** The others make room for the one that is in the hand. */
  const styleOf = (index: number, height: number) => {
    if (!drag) return undefined
    if (index === drag.from) return { transform: `translateY(${drag.by}px)`, zIndex: 1 }
    const shift = index > drag.from && index <= drag.to ? -height : index < drag.from && index >= drag.to ? height : 0
    return { transform: `translateY(${shift}px)`, transition: 'transform .15s' }
  }
  return { list, grab, styleOf, dragged: drag?.from }
}
