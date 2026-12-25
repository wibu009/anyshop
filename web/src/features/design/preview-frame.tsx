import { useCallback, useEffect, useRef, useState } from 'react'
import type { Item } from '../configuration/types'
import type { Edit } from '../../shop/edit-overlay'
import { t } from '../../shared/i18n/t'

export type Device = 'Phone' | 'Tablet' | 'Computer'
const sizes: Record<Device, [width: number, height: number]> = { Phone: [390, 844], Tablet: [820, 1180], Computer: [1280, Infinity] }

type Message = (Edit | { type: 'ready' } | { type: 'move-item'; block: number; item: number; change: Item }) & { path?: string }

interface Props {
  draft: unknown
  path: string
  device: Device
  /** The names of the blocks, for the frame around them. */
  names: Record<string, string>
  /** The page has as many blocks as it can have. */
  isFull: boolean
  selected?: number
  /** Somebody did something right on the page. */
  onEdit: (page: string, edit: Exclude<Message, { type: 'ready' }>) => void
}

/** The real web shop in a frame. It gets the design by message, so nothing has to be saved to see it. */
export function PreviewFrame({ draft, path, device, names, isFull, selected, onEdit }: Props) {
  const frame = useRef<HTMLIFrameElement>(null)
  const box = useRef<HTMLDivElement>(null)
  const [space, setSpace] = useState<[number, number]>([1000, 800])
  const [isReady, setIsReady] = useState(false)
  const send = useCallback((message: object) => frame.current?.contentWindow?.postMessage(message, window.location.origin), [])
  useEffect(() => {
    const receive = (e: MessageEvent<Message>) => {
      if (e.source !== frame.current?.contentWindow || e.origin !== window.location.origin) return
      if (e.data.type === 'ready') return setIsReady(true)
      if (['select-block', 'block-action', 'edit-text', 'move-item', 'editing', 'history'].includes(e.data.type)) onEdit(e.data.path === '/' ? 'home' : (e.data.path ?? '').slice(1), e.data)
    }
    window.addEventListener('message', receive)
    return () => window.removeEventListener('message', receive)
  }, [onEdit])
  useEffect(() => {
    const observer = new ResizeObserver(([entry]) => setSpace([entry!.contentRect.width, entry!.contentRect.height]))
    observer.observe(box.current!)
    return () => observer.disconnect()
  }, [])
  useEffect(() => {
    if (isReady) send({ type: 'names', names, isFull })
  }, [isReady, names, isFull, send])
  useEffect(() => {
    if (isReady) send({ type: 'draft', draft })
  }, [isReady, draft, send])
  useEffect(() => {
    if (isReady) send({ type: 'go', path })
  }, [isReady, path, send])
  useEffect(() => {
    if (isReady) send({ type: 'show-block', block: selected ?? null })
  }, [isReady, selected, path, send])
  const [width, most] = sizes[device]
  // A wide screen is shown smaller, so a small window also shows how it looks on a computer.
  const scale = Math.min(1, space[0] / width, device === 'Phone' ? Math.max(0.7, space[1] / most) : 1)
  const height = Math.min(most, space[1] / scale)
  return (
    <div className="canvas">
      <div ref={box}>
        <div className="device" data-device={device} style={{ width: width * scale, height: height * scale }}>
          <iframe ref={frame} title={t('Preview of the web shop')} src="/?preview=1" style={{ width, height, transform: `scale(${scale})` }} />
        </div>
      </div>
    </div>
  )
}
