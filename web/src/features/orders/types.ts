import { type Unit } from '../../shared/lib/units'
import type { Actor, Decimal } from '../../shared/api/types'
import type { OnlineOrder, RefundRequest } from '../online/types'
import type { Discount } from '../../shared/lib/discount'

export interface SaleLine {
  variantId: string
  quantity?: string
  serial?: string
  discount?: Discount
  extras?: string[]
  note?: string
  /** Something that a table ordered before. */
  tabLineId?: string
}

/** What a rule of the shop did to a sale. */
export interface AppliedRule {
  key: string
  name: string
  do: 'Percent' | 'Amount' | 'CheapestFree' | 'FreeDelivery' | 'Refuse' | 'Confirm' | 'Remind'
  /** How much cheaper it made the sale. */
  amount: Decimal
  text: string | null
  /** The code that it needs. */
  code?: string | null
}

export interface Quote {
  currency: string
  subtotal: Decimal
  discount: Decimal
  tax: Decimal
  total: Decimal
  lines: { variantId: string; serial: string | null; quantity: Decimal; unitPrice: Decimal; discount: Decimal; lineTotal: Decimal }[]
  rules: AppliedRule[]
  /** Why the code of the customer does nothing. */
  codeProblem?: string | null
  /** The part of the discount that points pay. Missing in what a till calculates itself. */
  pointsDiscount?: Decimal
  earnsPoints?: number
}

export interface ExchangeQuote {
  returned: Decimal
  sale: Quote
  /** What the customer pays, or gets back if it is negative. */
  difference: Decimal
}

/** What a scanned code belongs to. */
export interface Scan {
  variantId: string
  productName: string
  serial: string | null
  needsSerial: boolean
  /** Only from the label of a scale. */
  quantity?: Decimal | null
}

export interface OrderSummary {
  id: string
  number: string
  channel: 'Counter' | 'Online'
  /** Where an online order came from. */
  source?: string | null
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
  options: string
  sku: string
  serial: string | null
  quantity: Decimal
  unit?: Unit
  /** What is in one bundle. */
  parts: { name: string; amount: Decimal }[]
  /** 0 for no warranty. */
  warrantyMonths: number
  unitPrice: Decimal
  discount: Decimal
  orderDiscount: Decimal
  taxRate: Decimal
  taxAmount: Decimal
  lineTotal: Decimal
  /** null for people who may not see costs, like the profit. */
  unitCost: Decimal | null
  profit: Decimal | null
  returnedQuantity: Decimal
  returnableQuantity: Decimal
  /** What the customer asked for. */
  note?: string | null
}

export interface MoneyRecord {
  id: string
  method: string
  amount: Decimal
  createdAt: string
  actor: Actor
}

export interface Payment extends MoneyRecord {
  cashReceived: Decimal | null
  change: Decimal | null
  /** What the bank wrote next to a transfer. */
  reference: string | null
}

export interface OrderLink {
  id: string
  number: string
}

export interface GoodsReturn {
  id: string
  locationId: string
  amount: Decimal
  exchangedFor: OrderLink | null
  createdAt: string
  actor: Actor
  lines: { orderLineId: string; quantity: Decimal; condition: string; amount: Decimal }[]
}

export interface Order extends OrderSummary {
  locationId: string
  subtotal: Decimal
  discount: Decimal
  discountReason: string | null
  pricesIncludeTax: boolean
  tax: Decimal
  returnableUntil: string | null
  exchangedFrom: OrderLink | null
  lines: OrderLine[]
  payments: Payment[]
  refunds: MoneyRecord[]
  returns: GoodsReturn[]
  /** null for a counter sale. */
  online: OnlineOrder | null
  /** What the shop owes the customer. */
  owed: Decimal
  refundRequests: RefundRequest[]
  /** Who bought it at the counter, if the shop knows. */
  customer: { id: string; name: string } | null
  /** What this customer still has to pay for it. */
  due: Decimal
  /** Whose tab was paid with it. */
  table: string | null
  points: { spent: number; discount: Decimal; earned: number; balance: number } | null
  /** Only for sales that a till made without a connection. */
  offline: { till: string; soldBy: Actor; receivedAt: string } | null
  /** What the rules of the shop did to it. */
  rules: AppliedRule[]
}
