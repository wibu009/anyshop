import type { Actor, Decimal } from '../../shared/api/types'

/** Somebody at the counter, as whoever sells sees them. */
export interface CustomerMatch {
  id: string
  name: string
  /** Only the last digits for people who may not see contact details. */
  phone: string
  /** Whose prices they pay. */
  group: string | null
  due: Decimal
  creditLeft: Decimal
  /** Below zero if goods came back whose points were spent. */
  points: number
  /** What one point takes off a sale. 0 if nobody can use them. */
  pointWorth: Decimal
}

export interface Customer {
  id: string
  name: string
  phone: string
  note: string | null
  creditLimit: Decimal
  due: Decimal
  oldestUnpaidAt: string | null
  /** Whose prices they pay. */
  groupId: string | null
}

/** Customers with prices of their own, such as resellers. */
export interface CustomerGroup {
  id: string
  name: string
  /** What they pay less for everything that has no price of its own for them. */
  percent: Decimal
  customers: number
}

export interface CustomerHistory {
  customer: Customer
  isMasked: boolean
  isRemoved: boolean
  orderCount: number
  orders: { id: string; number: string; channel: 'Counter' | 'Online'; source: string | null; status: string; currency: string; total: Decimal; due: Decimal; createdAt: string }[]
  payments: { id: string; amount: Decimal; createdAt: string; actor: Actor }[]
  /** Of the account in the web shop that somebody has connected. */
  accountEmail: string | null
  /** The shop gives points, or takes them. */
  usesPoints: boolean
  points: number
  pointMoves: { id: string; kind: 'Earned' | 'Spent' | 'TakenBack' | 'GivenBack' | 'Corrected'; points: number; orderId: string | null; reason: string | null; createdAt: string; actor: Actor }[]
}

/** Who buys, and how much of it they pay another time. It waits together with a sale on hold. */
export interface Buyer {
  id: string
  /** Not known for a sale that waited: this browser keeps no names. */
  name?: string
  later: string
  /** How many points they use. Not kept with a sale on hold, because they can be spent in between. */
  points?: number
}
