import type { Actor, Decimal } from '../../shared/api/types'

export interface ColumnDefinition {
  title: string
  value: string
}

export interface SheetDefinition {
  title: string
  book: string
  by: string
  columns: ColumnDefinition[]
  accounts?: string[]
  kinds?: string[]
  opening?: boolean
}

export interface FigureDefinition {
  key: string
  title: string
  sum?: string
  add?: string[]
  subtract?: string[]
  taxRate?: number
  kinds?: string[]
  above?: number
  percent?: number
  notNegative?: boolean
  note?: string
}

/** A set of books as it is written in the configuration. */
export interface PackDefinition {
  name: string
  country?: string
  period: 'month' | 'quarter' | 'year'
  about?: string
  notice?: string
  sources?: string[]
  sheets: SheetDefinition[]
  figures: FigureDefinition[]
}

export interface Pack {
  key: string
  name: string
  country: string | null
  period: PackDefinition['period']
  about: string | null
  sources: string[]
  /** The shop made or changed it. */
  isOwn: boolean
  definition: PackDefinition
}

export interface Cell {
  text: string | null
  number: Decimal | null
}

export interface Books {
  pack: string
  from: string
  to: string
  today: string
  currency: string
  /** Nobody has verified the form. */
  notice: string
  localNotice: string | null
  figures: { title: string; amount: Decimal; note: string | null }[]
  sheets: { title: string; columns: string[]; rows: { cells: Cell[]; orderId: string | null }[]; rowCount: number; totals: Cell[] }[]
  closed: { id: string; from: string; to: string; closedAt: string; changes: { name: string; then: Decimal; now: Decimal }[] } | null
}

export interface ClosedPeriod {
  id: string
  from: string
  to: string
  closedAt: string
  closedBy: Actor
  openedAt: string | null
  openedBy: Actor | null
  openedWhy: string | null
}

export interface Expense {
  id: string
  day: string
  kind: string
  text: string
  partner: string | null
  document: string | null
  total: Decimal
  taxRate: Decimal
  tax: Decimal
  paidFrom: 'Bank' | 'Drawer' | 'Owner'
  reversesId: string | null
  isReversed: boolean
  createdAt: string
  actor: Actor
}
