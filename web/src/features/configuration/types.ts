import type { Actor } from '../../shared/api/types'

export type Item = Record<string, unknown>

/** value null removes the item. */
export interface Change {
  section: string
  key: string
  value: Item | null
}

export interface Difference {
  section: string
  key: string
  kind: 'Added' | 'Changed' | 'Removed'
  before: Item | null
  after: Item | null
}

export interface Problem {
  section: string
  key: string
  field: string
  message: string
}

export interface Feature {
  key: string
  name: string
  description: string
  isEnabled: boolean
}

export interface Configuration {
  version: number
  sections: Record<string, Record<string, Item>>
  features: Feature[]
}

export interface DraftSummary {
  id: string
  title: string
  status: 'Open' | 'Published' | 'Discarded'
  revision: number
  isApproved: boolean
  createdBy: Actor
  updatedAt: string
}

export interface Draft {
  id: string
  title: string
  status: 'Open' | 'Published' | 'Discarded'
  revision: number
  baseVersion: number
  currentVersion: number
  isOutdated: boolean
  changes: Change[]
  preview: Difference[]
  problems: Problem[]
  approval: { by: Actor; at: string } | null
  publishedVersion: number | null
  createdBy: Actor
  createdAt: string
  updatedAt: string
}

export interface VersionSummary {
  number: number
  source: 'Initial' | 'Draft' | 'RollBack'
  draftId: string | null
  restoredVersion: number | null
  publishedAt: string
  publishedBy: Actor
}

export interface Version extends VersionSummary {
  currentVersion: number
  changes: Difference[]
  rollBackPreview: Difference[]
  rollBackProblems: Problem[]
}
