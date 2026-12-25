import { useEffect } from 'react'
import { shopName } from '../shared/lib/format'

/** What search engines show. The server does the same in GetPageHead. */
export function plain(text: string) {
  const line = text
    .replaceAll('**', '')
    .split('\n')
    .map((l) => l.trim().replace(/^- /, ''))
    .filter(Boolean)
    .join(' ')
  return line.length > 200 ? `${line.slice(0, line.lastIndexOf(' ', 200) > 100 ? line.lastIndexOf(' ', 200) : 200)}…` : line
}

/** Without a title, the tab shows the name of the shop. With null, the page is still loading, and what the server wrote stays. */
export function useTitle(title?: string | null, description?: string) {
  useEffect(() => {
    if (title === null) return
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
