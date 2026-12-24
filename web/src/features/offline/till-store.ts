import type { OfflineSale, PriceList } from './types'
import type { User } from '../account/types'
import type { CashShiftSummary } from '../payments/types'
import type { ReceiptOrder } from '../orders/receipt'
import type { Shop } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What the browser remembers of the shop, from the last time it had a connection. */
export interface Remembered {
  user: User
  shop: Shop
  shifts: CashShiftSummary[]
  list: PriceList
}

export interface TillInfo {
  id: string
  status: 'Waiting' | 'Allowed' | 'Blocked' | 'Unknown'
  name: string
}

export interface WaitingSale {
  sale: OfflineSale
  receipt: ReceiptOrder
  /** Why the server did not take it. */
  problem?: string
}

interface State {
  till?: TillInfo
  remembered?: Remembered
  /** The last order number. */
  counter?: number
}

// IndexedDB and not the simpler storage: it has room for thousands of products, and two tabs cannot take the same number.
const open = () =>
  new Promise<IDBDatabase>((resolve, reject) => {
    const request = indexedDB.open('anyshop-till', 1)
    request.onupgradeneeded = () => {
      request.result.createObjectStore('state')
      request.result.createObjectStore('sales', { keyPath: 'sale.id' })
    }
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error ?? new Error(t('This browser cannot store anything.')))
  })

const result = <T>(request: IDBRequest<T>) =>
  new Promise<T>((resolve, reject) => {
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error ?? new Error(t('This browser could not read its storage.')))
  })

/** Does all of the work or nothing of it, and waits until it is saved. */
async function change<T>(work: (state: IDBObjectStore, sales: IDBObjectStore) => Promise<T>): Promise<T> {
  const database = await open()
  try {
    const transaction = database.transaction(['state', 'sales'], 'readwrite', { durability: 'strict' })
    const saved = new Promise<void>((resolve, reject) => {
      transaction.oncomplete = () => resolve()
      transaction.onabort = () => reject(transaction.error ?? new Error(t('This browser could not save it. Its storage may be full.')))
    })
    const value = await work(transaction.objectStore('state'), transaction.objectStore('sales'))
    await saved
    return value
  } finally {
    database.close()
  }
}

export const readState = <K extends keyof State>(key: K) => change((state) => result<State[K]>(state.get(key)))

export const writeState = <K extends keyof State>(key: K, value: State[K]) =>
  change(async (state) => void (value === undefined ? state.delete(key) : state.put(value, key)))

export const readSales = () =>
  change(async (_, sales) => ((await result(sales.getAll())) as WaitingSale[]).sort((a, b) => a.sale.number.localeCompare(b.sale.number)))

/** Takes the next number and saves the sale with it. Only after this, the sale has happened. */
export const saveSale = (prefix: string, make: (number: string) => WaitingSale) =>
  change(async (state, sales) => {
    const next = ((await result<number | undefined>(state.get('counter'))) ?? 0) + 1
    const sale = make(prefix + String(next).padStart(6, '0'))
    state.put(next, 'counter')
    sales.add(sale)
    return sale
  })

export const updateSale = (sale: WaitingSale) => change(async (_, sales) => void sales.put(sale))

/** It arrived. Its pieces are gone, although the saved price list still has them until it is loaded again. */
export const removeSale = ({ sale }: WaitingSale) =>
  change(async (state, sales) => {
    sales.delete(sale.id)
    const remembered = await result<Remembered | undefined>(state.get('remembered'))
    if (!remembered || !sale.lines.some((l) => l.serial)) return
    const isSold = (p: { variantId: string; serial: string }) => sale.lines.some((l) => l.variantId === p.variantId && l.serial === p.serial)
    state.put({ ...remembered, list: { ...remembered.list, pieces: remembered.list.pieces.filter((p) => !isSold(p)) } }, 'remembered')
  })
