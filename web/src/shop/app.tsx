import { useEffect, useState, useMemo } from 'react'
import { Falling } from './components/falling'
import { Shell } from './components/shell'
import { CartPage } from './pages/cart-page'
import { CheckoutPage } from './pages/checkout-page'
import { ContentPage } from './pages/content-page'
import { NotFound } from './pages/not-found'
import { AccountPage } from './pages/account-page'
import { WishesPage } from './pages/wishes-page'
import { OrderPage } from './pages/order-page'
import { RepairPage } from './pages/repair-page'
import { PaidPage } from './pages/paid-page'
import { ProductPage } from './pages/product-page'
import { ProductsPage } from './pages/products-page'
import { TablePage } from './pages/table-page'
import { TrackPage } from './pages/track-page'
import { isPreview, usePreview } from './preview'
import { useLocation } from './router'
import { isSharedDraft, loadSharedDraft } from './shared-draft'
import { ShopContext, useShop, type ShopState } from './shop-context'
import { loadFonts, themeAttributes, themeStyle } from './theme'
import type { Category, Front, Kind } from './types'
import { api, ApiError } from '../shared/api/client'
import { setShopFormat } from '../shared/lib/format'
import { loadAccount } from './account'
import { ErrorBoundary } from '../shared/ui/error-boundary'
import { t } from '../shared/i18n/t'
import { language } from '../shared/i18n/language'
import { paintPage, useBrightness, withBrightness } from './brightness'

/** Somebody who tries out a draft must not order anything by accident. */
function NoOrders() {
  return (
    <div className="inner simple">
      <h1>{t('This is only a draft')}</h1>
      <p>{t('Nobody can order here. The real shop is at the same address, without this link.')}</p>
    </div>
  )
}

function Page() {
  // With an event, prices begin and end. What is on the screen loads again then.
  const { front } = useShop()
  const during = String(front.eventEndsAt)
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
  if (name === 'table' && item) return isSharedDraft ? <NoOrders /> : <TablePage key={item} code={item} />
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
      return isSharedDraft ? <NoOrders /> : <CheckoutPage />
    case 'track':
      return <TrackPage />
    case 'account':
      return isSharedDraft || !front.hasAccounts ? <NotFound /> : <AccountPage />
    case 'wishes':
      return isSharedDraft || !front.hasAccounts ? <NotFound /> : <WishesPage />
    case 'repair':
      return <RepairPage key={hash} token={hash.slice(1)} />
    case 'order':
      return <OrderPage key={hash} token={hash.slice(1)} />
    default:
      return <ContentPage pageKey={name} />
  }
}

/** The staff also take orders while the web shop is closed, and their customers follow them. A café can have codes on its tables without a web shop. */
const isAboutOrder = (pathname: string) => /^\/(order|track|paid|table|repair|account)(\/|$)/.test(pathname)

/** Six hours. Longer timers are not exact, and a shop that was published in the meantime also shows up. */
const longest = 6 * 3_600_000

function useShopState() {
  const [state, setState] = useState<ShopState>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    let timer: ReturnType<typeof setTimeout> | undefined
    let isGone = false
    const again = (wait: number) => void (timer = setTimeout(() => void load().catch((e: unknown) => {
      if (isGone) return
      // The link has ended, or somebody published the draft.
      if (isSharedDraft && e instanceof ApiError && e.status === 404) setError(e)
      else again(60_000)
    }), wait))
    const load = async () => {
      if (isSharedDraft) {
        // The shop itself can still be closed, and then it has no products to show.
        const [{ draft, endsAt }, kinds, categories] = await Promise.all([loadSharedDraft(), api.get<Kind[]>('/web-shop/kinds').catch(() => []), api.get<Category[]>('/web-shop/categories').catch(() => [])])
        if (isGone) return
        setShopFormat(draft.front)
        setState({ front: draft.front, kinds, categories, draftPages: draft.pages, draftEndsAt: endsAt })
        // Somebody works on it right now.
        again(10_000)
        return
      }
      const front = await api.get<Front>(isAboutOrder(window.location.pathname) ? '/web-shop?order=true' : '/web-shop')
      const [kinds, categories] = front.isOnlyForOrders ? [[], []] : await Promise.all([api.get<Kind[]>('/web-shop/kinds'), api.get<Category[]>('/web-shop/categories')])
      if (isGone) return
      setShopFormat(front)
      setState({ front, kinds, categories })
      // An open page changes with the shop. Not all visitors in the same second, and never in a hurry if a clock is wrong.
      const wait = front.changesAt ? Date.parse(front.changesAt) - Date.now() + 1000 + Math.random() * 9000 : longest
      again(Math.min(longest, Math.max(30_000, wait)))
    }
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
  const brightness = useBrightness()
  const seen = useMemo(() => published && draft ? { ...published, front: { ...published.front, ...draft.front }, draftPages: draft.pages } : published, [published, draft])
  // Whoever designs the shop, or looks at a draft, sees exactly what was designed.
  const state = useMemo(() => (!seen || isPreview || isSharedDraft || seen.front.theme.brightness === false ? seen : { ...seen, front: { ...seen.front, theme: withBrightness(seen.front.theme, brightness) } }), [seen, brightness])
  const theme = state?.front.theme
  useEffect(() => {
    if (!theme) return
    loadFonts(theme)
    if (!isPreview && !isSharedDraft) paintPage(String(theme.page))
  }, [theme])

  const hasAccounts = state?.front.hasAccounts && !isPreview && !isSharedDraft
  useEffect(() => {
    // Without an answer, everybody can still order.
    if (hasAccounts) loadAccount().catch(() => undefined)
  }, [hasAccounts])

  const isOutside = state?.front.isOnlyForOrders && !isAboutOrder(pathname)
  if (error || isOutside) {
    const isClosed = isOutside || (error instanceof ApiError && error.status === 404)
    return (
      <div className="closed">
        <h1>{!isClosed ? t('The shop does not answer') : isSharedDraft ? t('This link has ended') : t('This shop is not open yet')}</h1>
        <p>{!isClosed ? t('Check your connection and load the page again.') : isSharedDraft ? t('Ask for a new one. Links to a draft work for a short time.') : t('Please come back later.')}</p>
      </div>
    )
  }
  if (!state || !theme || (isPreview && !draft)) return <div className="loading" aria-busy="true" />
  return (
    <div className="shop" style={themeStyle(theme)} {...themeAttributes(theme)} {...(isSharedDraft && { 'data-motion': 'none' })}>
      {state.draftEndsAt && <p className="draft-note">{t('Draft: only people with this link see it, until {part}.', { part: new Date(state.draftEndsAt).toLocaleTimeString(language, { timeStyle: 'short' }) })}</p>}
      <ShopContext value={state}>
        {pathname.startsWith('/table/') ? (
          // The menu of a table has its own list. The cart of the web shop would only confuse the guests.
          <ErrorBoundary key={pathname}>
            <main>
              <Page />
            </main>
          </ErrorBoundary>
        ) : (
          <Shell>
            <ErrorBoundary key={pathname}>
              <Page />
            </ErrorBoundary>
          </Shell>
        )}
        {/* Not where people compare, fill in and pay. */}
        {!['/products', '/product', '/cart', '/checkout', '/order', '/repair', '/account', '/paid', '/track', '/table'].some((path) => pathname === path || pathname.startsWith(`${path}/`)) && <Falling what={String(theme.falling)} />}
      </ShopContext>
    </div>
  )
}
