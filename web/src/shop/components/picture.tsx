import type { CSSProperties } from 'react'
import { Cover } from './cover'
import { useShop } from '../shop-context'

export const imageUrl = (id: string) => `/api/web-shop/media/${id}`

/** A product without a picture gets a drawn cover or its first letters, so a new shop does not look empty. */
export function ProductPicture({ id, name, kind, isMain }: { id?: string; name: string; kind?: string; isMain?: boolean }) {
  const { theme } = useShop().front
  if (!id && theme.covers !== 'letters') return <Cover name={name} kind={kind} />
  if (!id) {
    const letters = name.split(/\s+/).slice(0, 2).map((word) => word[0]).join('')
    return (
      <span className="picture placeholder" aria-hidden="true">
        {letters}
      </span>
    )
  }
  return (
    <span className="picture">
      {/* The name is always next to the picture, so it is not read twice. */}
      <img src={imageUrl(id)} alt="" loading={isMain ? 'eager' : 'lazy'} />
    </span>
  )
}

export function Picture(props: { id?: unknown; text?: string; className?: string; style?: CSSProperties }) {
  if (typeof props.id !== 'string' || !props.id) return null
  return <img className={props.className} style={props.style} src={imageUrl(props.id)} alt={props.text ?? ''} loading="lazy" />
}
