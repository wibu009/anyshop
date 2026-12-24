import { createContext, useContext } from 'react'
import type { Front, FrontPage, Kind } from './types'

export interface ShopState {
  front: Front
  kinds: Kind[]
  /** Only in the preview of a draft: its pages, which nobody published yet. */
  draftPages?: FrontPage[]
  /** Somebody opened the draft with a link that ends then. */
  draftEndsAt?: string
}

export const ShopContext = createContext<ShopState | null>(null)

export function useShop() {
  const shop = useContext(ShopContext)
  if (!shop) throw new Error('The shop is not loaded.')
  return shop
}
