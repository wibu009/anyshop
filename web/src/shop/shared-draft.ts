import type { Front, FrontPage } from './types'
import { api } from '../shared/api/client'

/**
 * Somebody with a link sees a draft that nobody published yet. The token is behind the #, so it reaches no log, and it is
 * read once, so the draft stays while people go to other pages.
 */
const token = /^#look=([\w.-]+)$/.exec(window.location.hash)?.[1]

export const isSharedDraft = token !== undefined

export interface SharedDraft {
  draft: { front: Front; pages: FrontPage[] }
  endsAt: string
}

export const loadSharedDraft = () => api.post<SharedDraft>('/web-shop/shared-draft', { token })
