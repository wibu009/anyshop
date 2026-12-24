import { useEffect, useState } from 'react'
import type { CartItem } from './cart'
import { useShop } from './shop-context'
import type { CartQuote } from './types'
import { api } from '../shared/api/client'

/** What the cart costs now. The server calculates it, and the old answer stays on the screen until the new one arrives. */
export function useQuote(items: CartItem[], delivery?: string) {
  // With an event, prices begin and end.
  const { front } = useShop()
  const [quote, setQuote] = useState<CartQuote>()
  const [error, setError] = useState<unknown>()
  const [turn, setTurn] = useState(0)
  const content = JSON.stringify({ lines: items.map((i) => ({ variantId: i.variantId, quantity: i.quantity })), delivery })
  useEffect(() => {
    if (items.length === 0) return
    let current = true
    api.post<CartQuote>('/web-shop/cart', JSON.parse(content)).then(
      (q) => {
        if (!current) return
        setQuote(q)
        setError(undefined)
      },
      (e: unknown) => current && setError(e),
    )
    return () => {
      current = false
    }
  }, [content, items.length, turn, front.eventEndsAt])
  return { quote: items.length > 0 ? quote : undefined, error, reload: () => setTurn((n) => n + 1) }
}
