import type { Actor, Decimal } from '../../shared/api/types'

export interface Quote {
  currency: string
  total: Decimal
  lines: { variantId: string; quantity: Decimal; unitPrice: Decimal; lineTotal: Decimal }[]
}

export interface OrderSummary {
  id: string
  number: string
  status: string
  paymentStatus: string
  fulfillmentStatus: string
  currency: string
  total: Decimal
  createdAt: string
  actor: Actor
}

export interface OrderLine {
  id: string
  variantId: string
  productName: string
  sku: string
  quantity: Decimal
  unitPrice: Decimal
  lineTotal: Decimal
  unitCost: Decimal
  profit: Decimal
  returnedQuantity: Decimal
}

export interface MoneyRecord {
  id: string
  method: string
  amount: Decimal
  createdAt: string
  actor: Actor
}

export interface GoodsReturn {
  id: string
  createdAt: string
  actor: Actor
  lines: { orderLineId: string; quantity: Decimal; condition: string }[]
}

export interface Order extends OrderSummary {
  channel: string
  locationId: string
  lines: OrderLine[]
  payments: MoneyRecord[]
  refunds: MoneyRecord[]
  returns: GoodsReturn[]
}
