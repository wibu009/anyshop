import type { Front, FrontPage } from './types'
import { api } from '../shared/api/client'

/**
 * Somebody with a link sees a draft that nobody published yet. The token is behind the #, so it reaches no log, and it is
 * read once, so the draft stays while people go to other pages.
 */
const token = /^#look=([\w.-]+)$/.exec(window.location.hash)?.[1]

export const isSharedDraft = token !== undefined

// A link that somebody pastes into a tab with the shop only changes the part behind the #.
window.addEventListener('hashchange', () => window.location.hash.startsWith('#look=') && window.location.reload())

export interface SharedDraft {
  draft: { front: Front; pages: FrontPage[] }
  endsAt: string
}

export const loadSharedDraft = () => api.post<SharedDraft>('/web-shop/shared-draft', { token })
