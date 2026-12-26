import { api, ApiError } from '../shared/api/client'
import { local, readStored, session, store } from '../shared/lib/storage'
import type { TrackedOrder } from './types'

export { newToken } from '../shared/lib/token'

/** Orders of this browser. Only the secret of the link is kept, so the page of an order always asks the server. */
export interface KnownOrder {
  token: string
  number: string
  placedAt: string
  /** In the account of whoever was signed in. */
  isMine?: boolean
  /** Only a link to look at it. */
  isFound?: boolean
}

const ordersKey = 'anyshop.orders'
/** What somebody typed at the checkout, until the tab closes. */
export const contactKey = 'anyshop.contact'
const pendingPrefix = 'anyshop.pending-order.'

export const knownOrders = () => readStored<KnownOrder[]>(local, ordersKey) ?? []

export function rememberOrder(token: string, order: TrackedOrder) {
  const others = knownOrders().filter((o) => o.number !== order.number)
  store(local, ordersKey, [{ token, number: order.number, placedAt: order.createdAt, ...(order.isMine && { isMine: true }), ...(!order.isOwnLink && { isFound: true }) }, ...others].slice(0, 20))
}


/** Where the customer continues at the payment gateway. */
export const startPayment = (token: string) => api.post<string>('/web-shop/orders/pay', { token })

export interface PendingOrder {
  id: string
  trackingToken: string
  lines: { variantId: string; quantity: number }[]
}

// Every order has its own entry, so two tabs never clear each other's.
const inMemory = new Map<string, PendingOrder>()

function storedKeys() {
  try {
    return Object.keys(localStorage).filter((key) => key.startsWith(pendingPrefix)).sort()
  } catch {
    return []
  }
}

/** An order whose answer never came. It may have been saved, so it is sent again and never made anew. */
export function pendingOrder(): PendingOrder | undefined {
  return [...inMemory.values()][0] ?? storedKeys().map((key) => readStored<PendingOrder>(local, key)).find((order) => order !== undefined)
}

export function forgetPending(id: string) {
  inMemory.delete(id)
  store(local, pendingPrefix + id, undefined)
}

/** Kept in the browser until the server gives a clear answer, so a lost connection never makes a second order. */
export async function sendOrder(body: PendingOrder) {
  inMemory.set(body.id, body)
  store(local, pendingPrefix + body.id, body)
  try {
    const order = await api.post<TrackedOrder>('/web-shop/orders', body)
    forgetPending(body.id)
    rememberOrder(body.trackingToken, order)
    return order
  } catch (e) {
    // "Too many requests" is not in the list: it says nothing about an earlier try that was saved.
    if (e instanceof ApiError && [400, 403, 404, 409].includes(e.status)) forgetPending(body.id)
    throw e
  }
}

/** Whoever signs out may have used the computer of somebody else. Nothing of theirs stays: no order of the account, none that was still on its way, and no address. */
export function forgetPerson(numbers: string[]) {
  store(local, ordersKey, knownOrders().filter((o) => !o.isMine && !numbers.includes(o.number)))
  inMemory.clear()
  storedKeys().forEach((key) => store(local, key, undefined))
  store(session, contactKey, undefined)
}
