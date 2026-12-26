import type { Unit } from '../shared/lib/units'
import type { ExtraGroup } from '../shared/lib/extras'
import type { JourneyStep } from '../shared/lib/journey'
import type { Decimal } from '../shared/api/types'

export type ThemeValue = string | number | boolean
export type Theme = Record<string, ThemeValue>

export interface PageLink {
  key: string
  title: string
  inMenu: boolean
  inFooter: boolean
}

export interface Front {
  /** Customers can sign in. */
  hasAccounts: boolean
  name: string
  currency: string
  currencyDecimals: number
  numberFormat: string
  currencyDisplay: string
  /** False while only people with an account see the web shop. */
  isOpen: boolean
  /** The web shop is closed, and this is only the frame around an order. */
  isOnlyForOrders: boolean
  theme: Theme
  logoText: string | null
  pages: PageLink[]
  /** The end of the event that is going on, for a countdown. */
  eventEndsAt: string | null
  /** Whether something is cheaper now. */
  hasSale: boolean
  /** When the shop looks different the next time. */
  changesAt: string | null
}

export type BlockItem = Record<string, string>

/** A building block of a page. The server filled in every default, so all fields are there. */
export interface Block {
  type: string
  background: string
  space: string
  width: string
  items?: BlockItem[]
  [field: string]: unknown
}

export interface Page {
  title: string
  description: string
  blocks: Block[]
}

export interface PageImage {
  id: string
  description: string
  width: number
  height: number
}

export interface FrontPage {
  key: string
  page: Page
  images: PageImage[]
}

/** What customers say. */
export interface Rating {
  average: Decimal
  count: number
}

export interface ProductSummary {
  id: string
  rating: Rating | null
  slug: string
  name: string
  kind: string
  price: Decimal
  priceTo: Decimal
  /** What the cheapest variant costs without the sale. */
  regularPrice: Decimal | null
  isInStock: boolean
  /** Nothing is left, but customers can order it before the goods are there. */
  isPreorder: boolean
  unit: Unit
  /** Only if there is nothing to choose. */
  variantId: string | null
  imageIds: string[]
}

export interface ProductList {
  total: number
  products: ProductSummary[]
}

export interface Kind {
  key: string
  name: string
  products: number
  filters: { key: string; name: string; values: string[] }[]
}

/** A shelf of the shop. */
export interface Category {
  slug: string
  name: string
  /** The address of the one that it is in. */
  parent: string | null
  products: number
}

export interface ProductVariant {
  id: string
  options: Record<string, string>
  price: Decimal
  regularPrice: Decimal | null
  available: Decimal
  /** There is less than one customer can order. */
  isLimited: boolean
  /** What is in one bundle. */
  parts: { name: string; amount: Decimal }[]
  /** Nothing is left, but customers can order it, and it should come on this day. */
  expectedOn: string | null
  /** What each one costs for everybody who buys more, counted over all variants. */
  steps: { from: Decimal; price: Decimal }[]
}

export interface Product {
  id: string
  slug: string
  name: string
  description: string
  kindKey: string
  kind: string
  imageIds: string[]
  facts: { name: string; value: string }[]
  options: { key: string; name: string; values: string[] }[]
  variants: ProductVariant[]
  unit: Unit
  extras: ExtraGroup[]
  /** It is made for the customer, who can say how. */
  takesNote: boolean
  rating: Rating | null
}

export type PaymentChoice = 'OnReceipt' | 'BankTransfer' | 'Online'

export interface CartQuote {
  currency: string
  lines: {
    variantId: string
    productName: string
    options: string
    quantity: Decimal
    unit: Unit
    available: Decimal
    unitPrice: Decimal
    lineTotal: Decimal
    note: string | null
    /** Not all of it is there. The rest should come on this day. */
    expectedOn: string | null
  }[]
  goodsTotal: Decimal
  tax: Decimal
  pricesIncludeTax: boolean
  /** What the customer can pay in advance instead of everything. 0 if the shop does not offer it. */
  deposit: Decimal
  deliveryFee: Decimal
  total: Decimal
  freeDeliveryFrom: Decimal | null
  deliveryMethods: ('Delivery' | 'Pickup')[]
  paymentChoices: PaymentChoice[]
  hoursToPay: Decimal
  problems: string[]
  /** Who takes the payment if the customer pays online. */
  gatewayName: string | null
  arrives: { from: string; until: string }
  /** A carrier brings the goods, so the customer chooses the province and the ward from lists. */
  asksForPlace: boolean
  /** Until then, nobody can say what the delivery costs. */
  needsPlace: boolean
  /** Who said the fee and the day. */
  carrier: string | null
  /** Why the code does nothing. */
  codeProblem: string | null
  /** Free wherever it goes. */
  isDeliveryFree: boolean
  pickupAt: { name: string; address: string | null } | null
  /** What the rules of the shop did, and what the customer has to confirm. */
  rules: { key: string; name: string; do: string; amount: Decimal; text: string | null; code: string | null }[]
}

export type Stage = 'WaitingForPayment' | 'Preparing' | 'Ready' | 'OnTheWay' | 'DeliveryFailed' | 'Done' | 'Cancelled'

export interface Address {
  id: string
  name: string
  phone: string
  street: string
  ward: string | null
  province: string | null
}

/** A customer who is signed in. */
export interface Account {
  email: string
  name: string | null
  phone: string | null
  addresses: Address[]
  /** IDs of products. */
  wishes: string[]
  orders: { number: string; isOnline: boolean; status: string; currency: string; total: Decimal; createdAt: string; goods: string[] }[]
  /** What the counter knows, if somebody of the shop has connected both. */
  customer: { group: string | null; points: number; pointWorth: Decimal; due: Decimal } | null
}

export interface TrackedOrder {
  /** Products that the customer can write about, and what they wrote. */
  toReview: { productId: string; name: string; rating: number | null; text: string | null; writtenBy: string | null; status: 'Waiting' | 'Approved' | 'Rejected' | null }[]
  /** It belongs to no account yet, and somebody is signed in. */
  isClaimable: boolean
  /** False for a link that the number and the phone number opened. */
  isOwnLink: boolean
  /** In the account of whoever is signed in. */
  isMine: boolean
  number: string
  stage: Stage
  delivery: 'Delivery' | 'Pickup'
  payment: PaymentChoice
  currency: string
  goodsTotal: Decimal
  deliveryFee: Decimal
  total: Decimal
  amountPaid: Decimal
  amountRefunded: Decimal
  amountDue: Decimal
  createdAt: string
  payBefore: string | null
  returnableUntil: string | null
  cancelReason: string | null
  canCancel: boolean
  contactName: string
  contactPhone: string
  transfer: { bankName: string; accountNumber: string; holder: string; amount: Decimal; message: string; qrText: string | null } | null
  shipment: { carrier: string; trackingCode: string | null; sentAt: string } | null
  lines: { productName: string; options: string; serial: string | null; quantity: Decimal; unit: Unit; unitPrice: Decimal; lineTotal: Decimal; note: string | null }[]
  /** Only while the customer can still pay online. */
  online: { gateway: string | null; isBeingChecked: boolean; problem: string | null } | null
  /** The days on which the goods should arrive, or be ready to be picked up. */
  arrives: { from: string; until: string } | null
  isLate: boolean
  journey: JourneyStep[]
  pickupAt: { name: string; address: string | null } | null
  /** What the customer pays in advance. 0 without a deposit. */
  deposit: Decimal
  /** What has to be paid before the shop goes on. */
  dueNow: Decimal
  /** Some of the goods should come into the shop on this day. */
  waitsFor: string | null
}
