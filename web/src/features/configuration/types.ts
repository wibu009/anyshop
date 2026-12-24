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
  title: string
  lines: { label: string; before: string | null; after: string | null }[]
  warnings: string[]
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

export interface Setting {
  key: string
  group: string
  name: string
  description: string
  /** What a value must be, in words. */
  requirement: string
  value: string | number | boolean
  default: string | number | boolean
  choices: string[] | null
}

export interface Preset {
  key: string
  kind: 'Shop' | 'Look' | 'Page'
  name: string
  description: string
  /** The theme that the preset sets. */
  theme: Item | null
  /** The start page that the preset sets. */
  home: Item | null
}

export interface Configuration {
  version: number
  sections: Record<string, Record<string, Item>>
  features: Feature[]
  retiredKeys: { section: string; key: string; name: string }[]
}

export interface DraftSummary {
  id: string
  title: string
  status: 'Open' | 'Published' | 'Discarded'
  revision: number
  isApproved: boolean
  createdBy: Actor
  updatedBy: Actor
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
  updatedBy: Actor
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
