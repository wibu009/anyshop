import type { Actor, Decimal } from '../../shared/api/types'

export interface Location {
  id: string
  name: string
  /** The web shop sells the stock of this location. */
  sellsOnline: boolean
  /** For the receipts. */
  address: string | null
  /** Only for the history. Nothing new can happen there. */
  isClosed: boolean
  latitude: number | null
  longitude: number | null
}

/** Where goods are between two locations. */
export const inTransitId = '00000000-0000-0000-0000-000000000001'

export interface Transfer {
  id: string
  from: string
  to: string
  note: string | null
  sentAt: string
  sentBy: Actor
  closedAt: string | null
  closedBy: Actor | null
  cameBack: boolean
  canReceive: boolean
  canTakeBack: boolean
  lines: { id: string; name: string; sku: string; serial: string | null; quantity: Decimal; arrived: Decimal | null }[]
}

export interface StockLevel {
  variantId: string
  locationId: string
  onHand: Decimal
  /** The part that online orders hold. */
  reserved: Decimal
  /** The part that nobody may sell any more. */
  expired: Decimal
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
  batch: { code: string; expiresOn: string | null } | null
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
