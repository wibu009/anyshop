import type { Actor, Decimal } from '../../shared/api/types'

export interface Location {
  id: string
  name: string
}

export interface StockLevel {
  variantId: string
  locationId: string
  onHand: Decimal
}

export interface Movement {
  id: number
  variantId: string
  locationId: string
  quantity: Decimal
  unitCost: Decimal
  reason: string
  sourceId: string
  createdAt: string
  actor: Actor
}
