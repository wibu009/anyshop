// Money and quantities are strings on purpose: a JavaScript number is floating point.
// The server does all arithmetic; the browser only shows and sends values.
export type Decimal = string

export type AttributeKind = 'Text' | 'Number' | 'YesNo' | 'Choice'

export interface AttributeDefinition {
  key: string
  name: string
  kind: AttributeKind
  required: boolean
  choices: string[]
}

export interface ProductType {
  id: string
  name: string
  trackingMode: string
  attributes: AttributeDefinition[]
}

export interface User {
  id: string
  email: string
  type: string
}

export interface Actor {
  type: string
  name: string
  onBehalfOf: string | null
}

export interface Variant {
  id: string
  sku: string
  price: Decimal
  averageCost: Decimal
}

export interface Product {
  id: string
  productTypeId: string
  name: string
  attributes: Record<string, string | number | boolean>
  variants: Variant[]
}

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

/** The server answered and said no. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    message: string,
    readonly fields: Record<string, string>,
  ) {
    super(message)
  }
}

/** No usable answer arrived, so the request may or may not have been saved. */
export class NoAnswerError extends Error {
  constructor() {
    super('The server did not answer. Check that it is running and try again.')
  }
}

/** Fired when the server no longer accepts the session. */
export const signedOutEvent = 'anyshop:signed-out'

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response
  let data: unknown
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    const text = await response.text()
    data = text ? JSON.parse(text) : undefined
  } catch {
    throw new NoAnswerError()
  }
  if (response.ok) return data as T

  if (response.status === 401) {
    window.dispatchEvent(new Event(signedOutEvent))
    throw new ApiError(401, 'signed_out', 'Your session has ended. Sign in again.', {})
  }

  const problem = data as { title?: string; code?: string; errors?: Record<string, string> } | undefined
  if (!problem?.title) throw new NoAnswerError()
  throw new ApiError(response.status, problem.code ?? 'unknown', problem.title, problem.errors ?? {})
}

export const api = {
  get: <T>(path: string) => request<T>('GET', path),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
}
