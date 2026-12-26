import { useEffect, useState } from 'react'
import type { CatalogItem } from './use-catalog'
import { api } from '../../shared/api/client'

/** What the products cost at a location, or normally without one. The server decides again when it calculates a sale. */
export function useShelf(items: CatalogItem[], locationId: string) {
  const [prices, setPrices] = useState<Map<string, string>>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    let current = true
    setPrices(undefined)
    setError(undefined)
    if (locationId) {
      api.get<{ variantId: string; price: string }[]>(`/shelf-prices?locationId=${locationId}`).then(
        (all) => current && setPrices(new Map(all.map((p) => [p.variantId, p.price]))),
        (e: unknown) => current && setError(e),
      )
    }
    return () => {
      current = false
    }
  }, [locationId])
  return {
    items: prices?.size ? items.map((item) => (prices.has(item.id) ? { ...item, price: prices.get(item.id)!, salePrice: null } : item)) : items,
    /** False while nobody knows the prices of the location. */
    isKnown: !locationId || prices !== undefined,
    error,
  }
}
