import type { Actor, Decimal } from '../../shared/api/types'

export interface CashShiftSummary {
  id: string
  locationId: string
  register: string
  isOpen: boolean
  openedAt: string
  openedBy: Actor
  closedAt: string | null
  expectedCash: Decimal | null
  countedCash: Decimal | null
  difference: Decimal | null
}

export interface CashShift {
  id: string
  locationId: string
  register: string
  isOpen: boolean
  openedAt: string
  openedBy: Actor
  closedAt: string | null
  closedBy: Actor | null
  cash: { openingFloat: Decimal; sales: Decimal; refunds: Decimal; added: Decimal; removed: Decimal; expected: Decimal }
  countedCash: Decimal | null
  difference: Decimal | null
  closingNote: string | null
  /** What came by bank transfer at the counter. It is not in the drawer. */
  transfers: Decimal
  movements: { id: string; kind: 'Added' | 'Removed'; amount: Decimal; reason: string; createdAt: string; actor: Actor }[]
}
