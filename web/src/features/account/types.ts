import type { Actor, Decimal } from '../../shared/api/types'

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
  hasValues: boolean
}

export interface User {
  id: string
  email: string
  name: string
  type: string
  isOwner: boolean
  role: string | null
  permissions: string[]
  /** null for all locations. */
  locationIds: string[] | null
  hasPasskey: boolean
  mustChangePassword: boolean
  /** null without an authenticator app. With one, its code belongs to the password. */
  authenticator: { addedAt: string; recoveryCodesLeft: number } | null
  /** The role asks for a passkey or an authenticator app, and there is none yet. */
  mustAddSecondStep: boolean
  /** Since when refunds and settings wait, because the owner stopped the shop. */
  stoppedAt: string | null
}

export interface Session {
  id: string
  device: string
  address: string | null
  createdAt: string
  lastUsedAt: string
  isCurrent: boolean
}

export interface Passkey {
  id: string
  name: string
  createdAt: string
  lastUsedAt: string | null
}

/** waitsUntil is null if the change is already in effect. */
export interface ChangeOutcome {
  waitsUntil: string | null
}

export interface Role {
  id: string
  name: string
  permissions: string[]
  maxDiscountPercent: Decimal
  maxRefund: Decimal | null
  needsSecondStep: boolean
}

export interface Roles {
  roles: Role[]
  permissions: string[]
}

export interface Staff {
  id: string
  email: string
  name: string
  roleId: string
  allLocations: boolean
  locationIds: string[]
  isDisabled: boolean
  mustChangePassword: boolean
  hasPasskey: boolean
  hasAuthenticator: boolean
}

export interface PendingChange {
  id: string
  summary: string
  status: 'Waiting' | 'Applied' | 'Cancelled'
  requestedBy: Actor
  requestedAt: string
  effectiveAt: string
  closedAt: string | null
}

export interface WorkLimits {
  requestsPerHour: number
  readPerDay: number
  changedPerDay: number
}

export interface AiJob {
  job: string
  name: string
  description: string
  limits: WorkLimits
}

export interface AiWorker {
  id: string
  name: string
  job: string
  responsible: string
  keyExpiresAt: string
  lastWorkedAt: string | null
  lockedAt: string | null
  /** Which limit it went over. */
  lockReason: string | null
  closedAt: string | null
  limits: WorkLimits
  requestsThisHour: number
  readToday: number
  changedToday: number
  /** It lives in the server, so nobody has its key. */
  isBuiltIn: boolean
}

export interface PayoutAccount {
  bankName: string
  bankCode: string | null
  accountNumber: string
  holder: string
}

export interface Security {
  payoutAccount: PayoutAccount | null
  dailyRefundLimit: Decimal | null
  notificationEmail: string | null
  canSendMessages: boolean
  hasStarted: boolean
  changes: PendingChange[]
  messages: { id: string; subject: string; body: string; createdAt: string; sentAt: string | null }[]
  /** null if the audit log is only in the shop. */
  auditCopy: { host: string; sentAt: string | null; failingSince: string | null } | null
}

/** What one account did in some days. */
export interface AccountWork {
  id: string
  name: string
  email: string
  isDisabled: boolean
  figures: { name: string; count: number; amount: Decimal | null }[]
  sessions: { id: string; device: string; address: string | null; createdAt: string; lastUsedAt: string; isOpen: boolean }[]
}
