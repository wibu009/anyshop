import { api, ApiError } from '../shared/api/client'
import type { TrackedOrder } from './types'

/** Orders of this browser. Only the secret of the link is kept, so the page of an order always asks the server. */
export interface KnownOrder {
  token: string
  number: string
  placedAt: string
}

const ordersKey = 'anyshop.orders'
const pendingKey = 'anyshop.pending-order'

export function knownOrders(): KnownOrder[] {
  try {
    return JSON.parse(localStorage.getItem(ordersKey) ?? '[]') as KnownOrder[]
  } catch {
    return []
  }
}

export function rememberOrder(token: string, order: TrackedOrder) {
  const others = knownOrders().filter((o) => o.number !== order.number)
  localStorage.setItem(ordersKey, JSON.stringify([{ token, number: order.number, placedAt: order.createdAt }, ...others].slice(0, 20)))
}

/** 32 random bytes in the letters that an address may contain. */
export function newToken() {
  const bytes = crypto.getRandomValues(new Uint8Array(32))
  return btoa(String.fromCharCode(...bytes))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '')
}

export interface PendingOrder {
  id: string
  trackingToken: string
}

/** An order whose answer never came. It may have been saved, so it is sent again and never made anew. */
export function pendingOrder(): PendingOrder | undefined {
  try {
    return JSON.parse(localStorage.getItem(pendingKey) ?? 'null') ?? undefined
  } catch {
    return undefined
  }
}

export const forgetPending = () => localStorage.removeItem(pendingKey)

/** Kept in the browser until the server gives a clear answer, so a lost connection never makes a second order. */
export async function sendOrder(body: PendingOrder) {
  localStorage.setItem(pendingKey, JSON.stringify(body))
  try {
    const order = await api.post<TrackedOrder>('/web-shop/orders', body)
    forgetPending()
    rememberOrder(body.trackingToken, order)
    return order
  } catch (e) {
    if (e instanceof ApiError && [400, 403, 404, 409, 429].includes(e.status)) forgetPending()
    throw e
  }
}
