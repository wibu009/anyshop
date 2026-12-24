import { useSyncExternalStore, type ComponentProps } from 'react'
import { flushSync } from 'react-dom'
import { changePage } from './transition'

const listeners = new Set<() => void>()
const notify = () => listeners.forEach((listener) => listener())
window.addEventListener('popstate', notify)
window.addEventListener('hashchange', notify)

export function navigate(to: string, replace = false) {
  if (replace) {
    history.replaceState(null, '', to)
    notify()
    return
  }
  changePage(() => {
    history.pushState(null, '', to)
    window.scrollTo(0, 0)
    // The browser takes the picture of the new page right after this.
    flushSync(notify)
  })
}

export const useLocation = () =>
  new URL(
    useSyncExternalStore(
      (listener) => {
        listeners.add(listener)
        return () => void listeners.delete(listener)
      },
      () => window.location.href,
    ),
  )

/** A link inside the shop changes the page without loading it again. Everything else is a normal link. */
export function Link({ href, ...rest }: ComponentProps<'a'> & { href: string }) {
  const isInside = href.startsWith('/') && !href.startsWith('/admin')
  return (
    <a
      {...rest}
      href={href}
      {...(!isInside && href.startsWith('https:') && { target: '_blank', rel: 'noopener noreferrer' })}
      onClick={(e) => {
        rest.onClick?.(e)
        if (!isInside || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return
        e.preventDefault()
        navigate(href)
      }}
    />
  )
}
