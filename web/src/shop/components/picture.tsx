import type { CSSProperties } from 'react'

export const imageUrl = (id: string) => `/api/web-shop/media/${id}`

/** A product without a picture gets its first letters on a calm surface, so a new shop does not look broken. */
export function ProductPicture({ id, name, isMain }: { id?: string; name: string; isMain?: boolean }) {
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
