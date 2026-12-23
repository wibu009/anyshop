import { api } from '../../shared/api/client'
import type { Change, Draft } from './types'

/** Creates a draft and opens it, so the person sees the preview before anything changes. */
export async function createDraft(title: string, changes: Change[]) {
  const draft = await api.post<Draft>('/configuration/drafts', { title, changes })
  window.location.hash = `#/configuration/drafts/${draft.id}`
}
