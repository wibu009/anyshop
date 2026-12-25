import { type Unit } from '../../shared/lib/units'
import type { ExtraGroup } from '../../shared/lib/extras'
import type { KeyedRule } from './rules'
import type { PaymentPart, TransferAccount } from '../payments/counter-payment'
import type { AppliedRule } from '../orders/types'
import type { Discount } from '../../shared/lib/discount'
import type { Actor, Decimal } from '../../shared/api/types'

export interface PriceListItem {
  id: string
  productName: string
  options: string
  sku: string
  barcode: string | null
  price: Decimal
  taxRate: Decimal
  hasSerials: boolean
  isArchived: boolean
  productId: string
  kind: string
  /** Missing in price lists that were saved before there were extras. */
  extras?: ExtraGroup[]
  hasStock?: boolean
  /** Missing in a list that was saved before there were bundles. */
  isBundle?: boolean
  unit?: Unit
}

export interface PriceListPiece {
  variantId: string
  serial: string
  price: Decimal | null
}

/** What a till needs to sell without a connection. */
export interface PriceList {
  /** The order numbers of the till start with it. */
  prefix: string
  locationId: string
  at: string
  goodUntil: string
  pricesIncludeTax: boolean
  maxDiscountPercent: Decimal
  discountReasonRequired: boolean
  /** One for each day on which the till can sell: what was sold before the first moment can come back until the second. */
  returnEnds: { soldBefore: string; until: string }[]
  receiptHeader: string
  receiptFooter: string
  receiptPaper: string
  items: PriceListItem[]
  pieces: PriceListPiece[]
  /** The rules of the shop. */
  rules: KeyedRule[]
  dayStartHour: number
  /** Lists that were saved before tills could take transfers have none. */
  transferAccount?: TransferAccount | null
  /** How the labels of a scale begin, or "Off". */
  scaleLabels?: string
}

export interface OfflineLine {
  variantId: string
  quantity?: string
  serial?: string
  discount?: Discount
  unitPrice: Decimal
  taxRate: Decimal
  ruleDiscount?: Decimal
  extras?: string[]
  note?: string
}

/** Exactly what the server gets once there is a connection. */
export interface OfflineSale {
  id: string
  tillId: string
  number: string
  soldAt: string
  soldBy: string
  pricesFrom: string
  pricesIncludeTax: boolean
  lines: OfflineLine[]
  discount?: Discount
  discountReason?: string
  rules?: AppliedRule[]
  total: Decimal
  cashReceived?: string
  transfer?: PaymentPart['transfer']
  cashShiftId?: string
}

export interface Till {
  id: string
  prefix: string
  name: string
  locationId: string
  status: 'Waiting' | 'Allowed' | 'Blocked'
  requestedAt: string
  requestedBy: Actor
  lastSaleAt: string | null
}

export interface ReceivedSale {
  id: string
  number: string
  till: string
  status: 'Recorded' | 'Waiting' | 'Rejected'
  isInTheBooks: boolean
  needsReview: boolean
  total: Decimal
  soldAt: string
  soldBy: Actor
  receivedAt: string
  problems: string[]
  lines: { name: string; serial: string | null; quantity: Decimal; unitPrice: Decimal }[]
  reviewedAt: string | null
  reviewedBy: Actor | null
  reviewNote: string | null
}
