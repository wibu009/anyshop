import { useSyncExternalStore } from 'react'
import type { Account } from './types'
import { api, ApiError } from '../shared/api/client'
import { forgetPerson } from './orders'
import { local, readStored, store } from '../shared/lib/storage'

const wishesKey = 'anyshop.wishes'
const mostWishes = 200
const listeners = new Set<() => void>()

interface State {
  /** Undefined until the server has answered. Null if nobody is signed in. */
  account?: Account | null
  /** IDs of products, the newest first. They stay in this browser until somebody signs in. */
  wishes: string[]
}

const readWishes = () => (readStored<string[]>(local, wishesKey) ?? []).filter((id) => typeof id === 'string')

let state: State = { wishes: readWishes() }

function change(next: Partial<State>) {
  state = { ...state, ...next }
  listeners.forEach((listener) => listener())
}

const subscribe = (listener: () => void) => {
  listeners.add(listener)
  return () => void listeners.delete(listener)
}

export const useAccount = () => useSyncExternalStore(subscribe, () => state.account)
export const useWishes = () => useSyncExternalStore(subscribe, () => state.wishes)

/** Asks who is signed in. What this browser remembered before goes into the account. */
export async function loadAccount() {
  let { account } = await api.get<{ account: Account | null }>('/web-shop/account')
  const own = readWishes()
  if (account && own.length > 0) {
    // What does not fit any more stays here.
    const missing = own.filter((id) => !account!.wishes.includes(id)).slice(0, mostWishes - account.wishes.length)
    if (missing.length > 0) {
      await api.post<void>('/web-shop/account/wishes', { add: missing })
      account = { ...account, wishes: [...missing, ...account.wishes] }
    }
    const rest = own.filter((id) => !account!.wishes.includes(id))
    store(local, wishesKey, rest.length > 0 ? rest : undefined)
  }
  change({ account, wishes: account ? account.wishes : own })
}

export async function signOut(isEverywhere: boolean) {
  await api.post<void>('/web-shop/account/sign-out', { isEverywhere })
  leaveNothing()
}

/** After signing out, or when the account is gone. */
export function leaveNothing() {
  forgetPerson(state.account?.orders.map((o) => o.number) ?? [])
  change({ account: null, wishes: readWishes() })
}

/** Its session has ended on the server. */
const forgetAccount = () => change({ account: null, wishes: readWishes() })

export async function setWish(productId: string, isWished: boolean) {
  const before = state.wishes
  const wishes = isWished ? [productId, ...before.filter((id) => id !== productId)] : before.filter((id) => id !== productId)
  change({ wishes })
  if (!state.account) return store(local, wishesKey, wishes.slice(0, mostWishes))
  try {
    await api.post<void>('/web-shop/account/wishes', isWished ? { add: [productId] } : { remove: [productId] })
  } catch (e) {
    // Signed out in the meantime: this browser remembers it instead.
    if (e instanceof ApiError && e.status === 409) {
      store(local, wishesKey, wishes)
      forgetAccount()
    } else change({ wishes: before })
  }
}
