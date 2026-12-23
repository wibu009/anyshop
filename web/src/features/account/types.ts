import type { Actor } from '../../shared/api/types'

export interface AiAssistant {
  id: string
  name: string
  responsible: string
  createdAt: string
  expiresAt: string
  revokedAt: string | null
}

export interface AuditEntry {
  id: number
  createdAt: string
  actor: Actor
  action: string
  subjectType: string
  subjectId: string
  summary: string
  before: unknown
  after: unknown
}

export interface User {
  id: string
  email: string
  type: string
}
