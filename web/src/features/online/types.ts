import type { JourneyStep } from '../../shared/lib/journey'
import type { Actor, Decimal } from '../../shared/api/types'

export type PaymentChoice = 'OnReceipt' | 'BankTransfer' | 'Online'

export interface OnlineOrderSummary {
  source: string
  id: string
  number: string
  status: string
  paymentStatus: string
  fulfillmentStatus: string
  isOnTheWay: boolean
  delivery: 'Delivery' | 'Pickup'
  payment: PaymentChoice
  customer: string
  phone: string
  currency: string
  total: Decimal
  createdAt: string
  payBefore: string | null
  isRefundWaiting: boolean
  /** Someone in the shop has to keep or send the order before this time. */
  confirmBefore: string | null
  /** What the shop still has to pay back. */
  owed: Decimal
  /** The part of it that a payment gateway was asked to pay back. */
  onItsWayBack: Decimal
  /** The customer paid, but the gateway keeps the money back. */
  isMoneyHeld: boolean
  /** The goods should be with the customer already. */
  isLate: boolean
  arriveUntil: string | null
  /** Packed, and the customer picks it up. */
  isReady: boolean
  isWaitingForMoney: boolean
  /** The goods it holds are gone, for example sold without a connection. */
  missesGoods: boolean
  /** A carrier comes for the goods. */
  isBooked: boolean
  /** The customer ordered before the goods were there. They should come on this day. */
  waitsFor: string | null
  /** The carrier says that it brought them back. */
  isBackFromCarrier: boolean
  /** Something went wrong at the carrier that people have to decide. */
  hasCarrierProblem: boolean
  /** The status of the last shipment. */
  shipment: Shipment['status'] | null
}

/** A counter sale whose customer waits for a refund to a bank account. */
export interface OwedSale {
  id: string
  number: string
  currency: string
  owed: Decimal
  createdAt: string
  isRefundWaiting: boolean
}

export interface Shipment {
  id: string
  carrier: string
  trackingCode: string | null
  /** What the carrier was told to collect. */
  toCollect: Decimal
  status: 'OnTheWay' | 'Delivered' | 'Failed' | 'CameBack'
  failureReason: string | null
  sentAt: string
  closedAt: string | null
  actor: Actor
  /** Who of the shop brings it, if no carrier does. */
  courier: Actor | null
}

export interface RefundRequest {
  id: string
  amount: Decimal
  /** null for people who may not see it. */
  destination: string | null
  status: 'Waiting' | 'Approved' | 'Rejected'
  requestedAt: string
  requestedBy: Actor
  decidedAt: string | null
  decidedBy: Actor | null
}

/** What the shop told the customer by email. */
export interface CustomerMessage {
  id: string
  news: string
  status: 'Waiting' | 'Sending' | 'Sent' | 'Skipped' | 'Failed'
  problem: string | null
  createdAt: string
  closedAt: string | null
}

/** The part of an order that a counter sale does not have. */
export interface OnlineOrder {
  messages: CustomerMessage[]
  source: string
  /** An order that a marketplace follows, so people do nothing with it here. */
  marketplace: { name: string; number: string; isFollowed: boolean; problem: string | null } | null
  delivery: 'Delivery' | 'Pickup'
  payment: PaymentChoice
  deliveryFee: Decimal
  payBefore: string | null
  confirmBefore: string | null
  isOnTheWay: boolean
  /** What the customer still has to pay. */
  due: Decimal
  cancelledAt: string | null
  cancelReason: string | null
  contact: { name: string; phone: string; email: string | null; address: string | null; note: string | null; isMasked: boolean; isRemoved: boolean }
  shipments: Shipment[]
  gatewayPayments: GatewayPayment[]
  gatewayRefunds: GatewayRefund[]
  arrives: { from: string; until: string } | null
  isLate: boolean
  journey: JourneyStep[]
  /** What the shop agreed with connected carriers. */
  bookings: Booking[]
  /** A carrier comes for the goods, so nothing else can happen to them. */
  isBooked: boolean
  /** What the customer pays in advance. 0 without a deposit. */
  deposit: Decimal
  isDepositPaid: boolean
  /** The part of what is due that comes before the goods. */
  dueNow: Decimal
  /** They are not there yet, or belong to orders that came earlier. */
  missesGoods: boolean
  /** Some of the goods should come into the shop on this day. */
  waitsFor: string | null
}

export interface Booking {
  id: string
  carrier: string
  isTest: boolean
  status: 'Waiting' | 'Booked' | 'Cancelling' | 'Gone' | 'Cancelled' | 'Refused'
  stage: string
  trackingCode: string | null
  toCollect: Decimal
  fee: Decimal | null
  problem: string | null
  /** Somebody has to look at it. */
  needsLook: boolean
  shipmentId: string | null
  paidOutAt: string | null
  createdAt: string
  actor: Actor
}

/** One try to pay through a gateway. */
export interface GatewayPayment {
  id: string
  gateway: string
  status: 'Open' | 'Paid' | 'Failed' | 'Held' | 'Abandoned'
  amount: Decimal
  receivedAmount: Decimal
  number: string | null
  detail: string | null
  startedAt: string
  /** What can still go back through the gateway. */
  refundable: Decimal
}

export interface GatewayRefund {
  id: string
  paymentId: string
  amount: Decimal
  status: 'Waiting' | 'Done' | 'Refused'
  /** The gateway gives no clear answer, so somebody has to look into its portal. */
  needsPerson: boolean
  detail: string | null
  requestedAt: string
  requestedBy: Actor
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
  locationId: string
  /** Who of the shop has the cash, if no carrier does. */
  courier: Actor | null
  /** When the carrier paid it out, as it says itself. */
  paidOutAt: string | null
  /** What the carrier charges for this parcel, and may have kept back. */
  carrierFee: Decimal | null
}

/** A payout of a carrier. */
export interface Settlement {
  id: string
  payments: number
  expected: Decimal
  received: Decimal
  note: string | null
  createdAt: string
  actor: Actor
}
