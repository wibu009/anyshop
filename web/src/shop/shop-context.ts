import { createContext, useContext } from 'react'
import type { Category, Front, FrontPage, Kind } from './types'
import { t } from '../shared/i18n/t'

export interface ShopState {
  front: Front
  kinds: Kind[]
  categories: Category[]
  /** Only in the preview of a draft: its pages, which nobody published yet. */
  draftPages?: FrontPage[]
  /** Somebody opened the draft with a link that ends then. */
  draftEndsAt?: string
}

export const ShopContext = createContext<ShopState | null>(null)

export function useShop() {
  const shop = useContext(ShopContext)
  if (!shop) throw new Error(t('The shop is not loaded.'))
  return shop
}
