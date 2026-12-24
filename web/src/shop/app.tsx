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
import { ShopContext, type ShopState } from './shop-context'
import { loadFonts, themeAttributes, themeStyle } from './theme'
import type { Front, Kind } from './types'
import { api, ApiError } from '../shared/api/client'
import { setShopFormat } from '../shared/lib/format'
import { ErrorBoundary } from '../shared/ui/error-boundary'

function Page() {
  const { pathname, hash } = useLocation()
  const [name = '', item, ...rest] = pathname.split('/').filter(Boolean).map((part) => {
    try {
      return decodeURIComponent(part)
    } catch {
      return part
    }
  })
  if (rest.length > 0) return <NotFound />
  if (name === 'product' && item) return <ProductPage key={item} slug={item} />
  if (name === 'paid' && item) return <PaidPage key={item} number={item} />
  if (item) return <NotFound />
  switch (name) {
    case '':
      return <ContentPage pageKey="home" />
    case 'products':
      return <ProductsPage />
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

function useShopState() {
  const [state, setState] = useState<ShopState>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    Promise.all([api.get<Front>('/web-shop'), api.get<Kind[]>('/web-shop/kinds')]).then(([front, kinds]) => {
      setShopFormat(front)
      setState({ front, kinds })
    }, setError)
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
        <Falling what={String(theme.falling)} />
      </ShopContext>
    </div>
  )
}
