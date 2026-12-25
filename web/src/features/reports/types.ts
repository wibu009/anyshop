import type { Decimal } from '../../shared/api/types'

export interface SalesFigures {
  orders: number
  sold: Decimal
  returned: Decimal
  tax: Decimal
  net: Decimal
  discounts: Decimal
  deliveryFees: Decimal
  /** null for people who may not see costs, like the profit. */
  cost: Decimal | null
  profit: Decimal | null
}

export interface SalesReport {
  from: string
  to: string
  /** The day that it is in the shop now. */
  today: string
  total: SalesFigures
  days: { day: string; figures: SalesFigures }[]
  products: { variantId: string; name: string; sku: string; quantity: Decimal; net: Decimal; profit: Decimal | null }[]
}

export interface MoneyReport {
  /** null if the report is limited to some locations. */
  methods: { method: string; received: Decimal; paidBack: Decimal }[] | null
  /** Selling a card brings money, and spending it does not. */
  giftCards: { sold: Decimal; spent: Decimal; paidOut: Decimal } | null
  shifts: { id: string; locationId: string; register: string; openedAt: string; closedAt: string; expected: Decimal; counted: Decimal; difference: Decimal }[]
}

export type LastSales = { variantId: string; at: string }[]

export interface StockReport {
  value: Decimal | null
  products: {
    variantId: string
    name: string
    sku: string
    onHand: Decimal
    reserved: Decimal
    value: Decimal | null
    lastReceivedAt: string | null
  }[]
}
