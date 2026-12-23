import type { Actor, Decimal } from '../../shared/api/types'

export interface Location {
  id: string
  name: string
  /** The web shop sells the stock of this location. */
  sellsOnline: boolean
}

export interface StockLevel {
  variantId: string
  locationId: string
  onHand: Decimal
  /** The part that online orders hold. */
  reserved: Decimal
}

export interface Movement {
  id: number
  variantId: string
  locationId: string
  quantity: Decimal
  /** null for people who may not see costs. */
  unitCost: Decimal | null
  reason: string
  sourceId: string
  createdAt: string
  actor: Actor
}

/** One piece with a serial number. */
export interface Piece {
  id: string
  variantId: string
  serial: string
  locationId: string
  status: string
  /** null for people who may not see costs. */
  unitCost: Decimal | null
  price: Decimal | null
  note: string | null
}

export interface Supplier {
  id: string
  name: string
  phone: string | null
  note: string | null
  isArchived: boolean
}

export interface CountLine {
  variantId: string
  expected: Decimal
  counted: Decimal | null
  expectedSerials: string[] | null
  countedSerials: string[] | null
  difference: Decimal | null
}

export interface CountSummary {
  id: string
  locationId: string
  status: 'Open' | 'Posted' | 'Cancelled'
  startedAt: string
  finishedAt: string | null
  actor: Actor
}

export interface Count extends CountSummary {
  lines: CountLine[]
}
