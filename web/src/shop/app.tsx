import { useEffect, useState } from 'react'
import { Falling } from './components/falling'
import { Shell } from './components/shell'
import { CartPage } from './pages/cart-page'
import { CheckoutPage } from './pages/checkout-page'
import { ContentPage } from './pages/content-page'
import { NotFound } from './pages/not-found'
import { OrderPage } from './pages/order-page'
import { PaidPage } from './pages/paid-page'
import { ProductPage } from './pages/product-page'
import { ProductsPage } from './pages/products-page'
import { TrackPage } from './pages/track-page'
import { isPreview, usePreview } from './preview'
import { useLocation } from './router'
import { ShopContext, useShop, type ShopState } from './shop-context'
import { loadFonts, themeAttributes, themeStyle } from './theme'
import type { Front, Kind } from './types'
import { api, ApiError } from '../shared/api/client'
import { setShopFormat } from '../shared/lib/format'
import { ErrorBoundary } from '../shared/ui/error-boundary'

function Page() {
  // With an event, prices begin and end. What is on the screen loads again then.
  const during = String(useShop().front.eventEndsAt)
  const { pathname, hash } = useLocation()
  const [name = '', item, ...rest] = pathname.split('/').filter(Boolean).map((part) => {
    try {
      return decodeURIComponent(part)
    } catch {
      return part
    }
  })
  if (rest.length > 0) return <NotFound />
  if (name === 'product' && item) return <ProductPage key={`${item} ${during}`} slug={item} />
  if (name === 'paid' && item) return <PaidPage key={item} number={item} />
  if (item) return <NotFound />
  switch (name) {
    case '':
      return <ContentPage pageKey="home" />
    case 'products':
      return <ProductsPage key={during} />
    case 'cart':
      return <CartPage />
    case 'checkout':
      return <CheckoutPage />
    case 'track':
      return <TrackPage />
    case 'order':
      return <OrderPage key={hash} token={hash.slice(1)} />
    default:
      return <ContentPage pageKey={name} />
  }
}

/** Six hours. Longer timers are not exact, and a shop that was published in the meantime also shows up. */
const longest = 6 * 3_600_000

function useShopState() {
  const [state, setState] = useState<ShopState>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    let timer: ReturnType<typeof setTimeout> | undefined
    let isGone = false
    const again = (wait: number) => void (timer = setTimeout(() => void load().catch(() => !isGone && again(60_000)), wait))
    const load = (): Promise<void> =>
      Promise.all([api.get<Front>('/web-shop'), api.get<Kind[]>('/web-shop/kinds')]).then(([front, kinds]) => {
        if (isGone) return
        setShopFormat(front)
        setState({ front, kinds })
        // An open page changes with the shop. Not all visitors in the same second, and never in a hurry if a clock is wrong.
        const wait = front.changesAt ? Date.parse(front.changesAt) - Date.now() + 1000 + Math.random() * 9000 : longest
        again(Math.min(longest, Math.max(30_000, wait)))
      })
    load().catch(setError)
    return () => {
      isGone = true
      clearTimeout(timer)
    }
  }, [])
  return { state, error }
}

export function App() {
  const { state: published, error } = useShopState()
  const draft = usePreview()
  const { pathname } = useLocation()
  const state = published && draft ? { ...published, front: { ...published.front, ...draft.front }, draftPages: draft.pages } : published
  const theme = state?.front.theme
  useEffect(() => {
    if (theme) loadFonts(theme)
  }, [theme])

  if (error) {
    const isClosed = error instanceof ApiError && error.status === 404
    return (
      <div className="closed">
        <h1>{isClosed ? 'This shop is not open yet' : 'The shop does not answer'}</h1>
        <p>{isClosed ? 'Please come back later.' : 'Check your connection and load the page again.'}</p>
      </div>
    )
  }
  if (!state || !theme || (isPreview && !draft)) return <div className="loading" aria-busy="true" />
  return (
    <div className="shop" style={themeStyle(theme)} {...themeAttributes(theme)}>
      <ShopContext value={state}>
        <Shell>
          <ErrorBoundary key={pathname}>
            <Page />
          </ErrorBoundary>
        </Shell>
        {/* Not where people compare, fill in and pay. */}
        {!['/products', '/product', '/cart', '/checkout', '/order', '/paid', '/track'].some((path) => pathname === path || pathname.startsWith(`${path}/`)) && <Falling what={String(theme.falling)} />}
      </ShopContext>
    </div>
  )
}
