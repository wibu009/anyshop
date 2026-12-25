import type { Actor, Decimal } from '../../shared/api/types'

/** Somebody at the counter, as whoever sells sees them. */
export interface CustomerMatch {
  id: string
  name: string
  /** Only the last digits for people who may not see contact details. */
  phone: string
  due: Decimal
  creditLeft: Decimal
}

export interface Customer {
  id: string
  name: string
  phone: string
  note: string | null
  creditLimit: Decimal
  due: Decimal
  oldestUnpaidAt: string | null
}

export interface CustomerHistory {
  customer: Customer
  isMasked: boolean
  isRemoved: boolean
  orderCount: number
  orders: { id: string; number: string; channel: 'Counter' | 'Online'; source: string | null; status: string; currency: string; total: Decimal; due: Decimal; createdAt: string }[]
  payments: { id: string; amount: Decimal; createdAt: string; actor: Actor }[]
}

/** Who buys, and how much of it they pay another time. It waits together with a sale on hold. */
export interface Buyer {
  id: string
  /** Not known for a sale that waited: this browser keeps no names. */
  name?: string
  later: string
}
