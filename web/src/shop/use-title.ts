import { useEffect } from 'react'
import { shopName } from '../shared/lib/format'

/** Without a title, the tab shows the name of the shop. */
export function useTitle(title?: string, description?: string) {
  useEffect(() => {
    document.title = title ? `${title} – ${shopName()}` : shopName()
    let tag = document.querySelector<HTMLMetaElement>('meta[name=description]')
    if (!tag) {
      tag = document.createElement('meta')
      tag.name = 'description'
      document.head.append(tag)
    }
    tag.content = description ?? ''
  }, [title, description])
}
