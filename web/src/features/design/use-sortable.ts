import { useRef, useState, type PointerEvent as Press } from 'react'

/** Drags the rows of a list with a mouse or a finger. The buttons for the keyboard are next to it. */
export function useSortable(onMove: (from: number, to: number) => void) {
  const list = useRef<HTMLOListElement>(null)
  const [drag, setDrag] = useState<{ from: number; to: number; by: number }>()
  const grab = (from: number) => (e: Press) => {
    if (e.button !== 0) return
    e.preventDefault()
    const rows = [...list.current!.children].map((row) => row.getBoundingClientRect())
    const [start, height] = [e.clientY, rows[from]!.height]
    let to = from
    const move = (m: PointerEvent) => {
      const middle = rows[from]!.top + height / 2 + m.clientY - start
      to = rows.filter((row, i) => (i < from ? middle > row.top + row.height / 2 : i > from && middle > row.top + row.height / 2)).length
      setDrag({ from, to, by: m.clientY - start })
    }
    const end = (last?: PointerEvent) => {
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', drop)
      window.removeEventListener('pointercancel', cancel)
      setDrag(undefined)
      if (last && to !== from) onMove(from, to)
    }
    const drop = (u: PointerEvent) => end(u)
    const cancel = () => end()
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', drop)
    window.addEventListener('pointercancel', cancel)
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
