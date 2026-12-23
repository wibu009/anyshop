import type { Actor, Decimal } from '../../shared/api/types'

export interface OnlineOrderSummary {
  id: string
  number: string
  status: string
  paymentStatus: string
  fulfillmentStatus: string
  isOnTheWay: boolean
  delivery: 'Delivery' | 'Pickup'
  payment: 'OnReceipt' | 'BankTransfer'
  customer: string
  phone: string
  currency: string
  total: Decimal
  createdAt: string
  payBefore: string | null
  isRefundWaiting: boolean
}

export interface Shipment {
  id: string
  carrier: string
  trackingCode: string | null
  status: 'OnTheWay' | 'Delivered' | 'Failed' | 'CameBack'
  failureReason: string | null
  sentAt: string
  closedAt: string | null
  actor: Actor
}

export interface RefundRequest {
  id: string
  amount: Decimal
  destination: string
  status: 'Waiting' | 'Approved' | 'Rejected'
  requestedAt: string
  requestedBy: Actor
  decidedAt: string | null
  decidedBy: Actor | null
}

/** The part of an order that only orders from the web shop have. */
export interface OnlineOrder {
  delivery: 'Delivery' | 'Pickup'
  payment: 'OnReceipt' | 'BankTransfer'
  deliveryFee: Decimal
  payBefore: string | null
  isOnTheWay: boolean
  /** What the customer still has to pay. */
  due: Decimal
  /** What the shop owes the customer. */
  owed: Decimal
  cancelledAt: string | null
  cancelReason: string | null
  contact: { name: string; phone: string; email: string | null; address: string | null; note: string | null; isMasked: boolean; isRemoved: boolean }
  shipments: Shipment[]
  refundRequests: RefundRequest[]
}

export interface OwedDeliveryCash {
  paymentId: string
  orderId: string
  number: string
  carrier: string
  trackingCode: string | null
  currency: string
  amount: Decimal
  collectedAt: string
}
