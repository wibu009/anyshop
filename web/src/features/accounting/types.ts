import type { Actor, Decimal } from '../../shared/api/types'
import { t } from '../../shared/i18n/t'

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
  note?: string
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
  words?: Record<string, string>
  sheets: SheetDefinition[]
  figures: FigureDefinition[]
}

export const accountNames: Record<string, string> = { Cash: t('Cash in the drawers'), Bank: t('Bank'), Carrier: t('Held by carriers'), Gateway: t('Payment gateway'), NoShift: t('Cash without a cash shift'), GiftCards: t('On gift cards'), Goods: t('Goods in stock') }

export interface Pack {
  key: string
  name: string
  country: string | null
  period: PackDefinition['period']
  about: string | null
  sources: string[]
  /** The shop made or changed it. */
  isOwn: boolean
  /** Removing an own form brings the one of AnyShop back. */
  hasOriginal: boolean
  definition: PackDefinition
}

export interface Packs {
  /** The day of the shop. This computer can be in another time zone. */
  today: string
  packs: Pack[]
  /** Own forms that this version cannot read. */
  unreadable: { key: string; problem: string }[]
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
  sheets: { title: string; note: string | null; columns: string[]; rows: { cells: Cell[]; orderId: string | null }[]; rowCount: number; totals: Cell[] }[]
  /** Every closed period that has one of these days. */
  closed: { id: string; from: string; to: string; closedAt: string; changes: { name: string; then: Decimal; now: Decimal }[] }[]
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

export interface Expenses {
  from: string
  to: string
  today: string
  expenses: Expense[]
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
  /** A drawer paid it, so taking it back needs one, too. */
  movesCash: boolean
  reversesId: string | null
  isReversed: boolean
  createdAt: string
  actor: Actor
}

/** Money that went from one account to another, or to a supplier. */
export interface MoneyMove {
  id: string
  day: string
  kind: string
  amount: Decimal
  fee: Decimal
  paidFrom: string | null
  partner: string | null
  text: string | null
  document: string | null
  movesCash: boolean
  reversesId: string | null
  isReversed: boolean
  createdAt: string
  actor: Actor
}

export interface Money {
  from: string
  to: string
  /** The day of the shop. This computer can be in another time zone. */
  today: string
  balances: { account: string; amount: Decimal }[]
  /** Money that nobody has paid yet. */
  debts: { kind: 'CustomersOwe' | 'ShopOwesSuppliers' | 'ShopOwesGiftCards'; amount: Decimal }[]
  moves: MoneyMove[]
}
