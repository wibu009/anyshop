import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react'
import type { PriceList } from './types'
import { readSales, readState, removeSale, updateSale, writeState, type Remembered, type TillInfo, type WaitingSale } from './till-store'
import { can } from '../account/user-context'
import type { User } from '../account/types'
import type { CashShiftSummary } from '../payments/types'
import { api, ApiError, NoAnswerError } from '../../shared/api/client'
import type { Shop } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

const refreshEvery = 5 * 60_000

/** Saves the application itself in the browser. Not while developing: its files change all the time there. */
function keepApplication() {
  if (import.meta.env.PROD && 'serviceWorker' in navigator) void navigator.serviceWorker.register('/admin/sw.js', { scope: '/admin/' }).catch(() => undefined)
  void navigator.storage?.persist?.().catch(() => false)
}

/** This browser as a till that can sell without a connection. */
function useTillState(user: User | null | undefined, isConnected: boolean) {
  const [till, setTill] = useState<TillInfo>()
  const [remembered, setRemembered] = useState<Remembered>()
  const [sales, setSales] = useState<WaitingSale[]>([])
  const [isLoaded, setIsLoaded] = useState(false)
  const [isSending, setIsSending] = useState(false)
  const sending = useRef(false)

  const load = useCallback(async () => {
    try {
      setTill(await readState('till'))
      setRemembered(await readState('remembered'))
      setSales(await readSales())
    } catch {
      // A browser without this storage is simply not a till.
    }
    setIsLoaded(true)
  }, [])

  /** Gets the newest prices. The server also says whether the owner has allowed this till. */
  const refresh = useCallback(async () => {
    const known = await readState('till').catch(() => undefined)
    if (!known) return
    try {
      const now = await api.get<{ status: TillInfo['status']; name: string; priceList: PriceList | null }>(`/offline-tills/${known.id}/price-list`)
      await writeState('till', { id: known.id, status: now.status, name: now.name })
      if (now.priceList) {
        const [me, shop, shifts] = await Promise.all([api.get<User>('/auth/me'), api.get<Shop>('/shop'), api.get<CashShiftSummary[]>('/cash-shifts?open=true')])
        await writeState('remembered', { user: me, shop, shifts, list: now.priceList })
        keepApplication()
      } else await writeState('remembered', undefined)
    } catch (e) {
      // For example after an old backup was restored. The owner has to allow it again.
      if (e instanceof ApiError && e.status === 404) await writeState('till', { ...known, status: 'Unknown' })
      else if (!(e instanceof ApiError || e instanceof NoAnswerError)) throw e
    }
    await load()
  }, [load])

  const send = useCallback(async () => {
    if (sending.current) return
    sending.current = true
    setIsSending(true)
    try {
      for (const waiting of await readSales()) {
        try {
          await api.post<void>('/offline-sales', waiting.sale)
          await removeSale(waiting)
        } catch (e) {
          // Without an answer or a session, all others would fail as well.
          if (!(e instanceof ApiError) || e.status === 401) break
          await updateSale({ ...waiting, problem: e.message })
        }
      }
    } finally {
      sending.current = false
      setIsSending(false)
      await load()
    }
  }, [load])

  useEffect(() => {
    void load()
    // Another tab may have sold something.
    const again = () => void load()
    window.addEventListener('focus', again)
    return () => window.removeEventListener('focus', again)
  }, [load])

  const isWorking = Boolean(user && isConnected && !user.mustChangePassword && can(user, 'Sell'))
  useEffect(() => {
    if (!isWorking) return
    const work = async () => {
      await send()
      await refresh()
    }
    void work().catch(() => undefined)
    const timer = setInterval(() => void work().catch(() => undefined), refreshEvery)
    return () => clearInterval(timer)
  }, [isWorking, send, refresh])

  /** A signed-out browser sells nothing. The sales that wait stay. */
  const forgetUser = useCallback(async () => {
    await writeState('remembered', undefined).catch(() => undefined)
    await load()
  }, [load])

  return useMemo(
    () => ({ till, remembered, sales, isLoaded, isSending, isConnected, isSignedOut: user === null, load, refresh, send, forgetUser }),
    [till, remembered, sales, isLoaded, isSending, isConnected, user, load, refresh, send, forgetUser],
  )
}

export type TillState = ReturnType<typeof useTillState>

export const TillContext = createContext<TillState | null>(null)

export function useTill() {
  const till = useContext(TillContext)
  if (!till) throw new Error(t('The till is missing.'))
  return till
}

export { useTillState }

/** Clocks are never exactly the same. */
const tolerance = 5 * 60_000

/** Sales need a price list that is not too old (rule 8.5). A clock from before the prices were saved is wrong, so it says nothing about their age. */
export const canSellOffline = ({ remembered }: Pick<TillState, 'remembered'>) =>
  remembered !== undefined && new Date(remembered.list.goodUntil) > new Date() && new Date(remembered.list.at).getTime() - tolerance < Date.now()

/** A sale on the normal page whose answer never came. Entering it again would sell it twice. */
export function hasUnansweredSale(userId: string) {
  try {
    return Object.keys(localStorage).some((key) => key.startsWith(`anyshop.unanswered.${userId}.sale.`))
  } catch {
    return false
  }
}
