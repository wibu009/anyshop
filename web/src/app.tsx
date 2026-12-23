import { useEffect, useState } from 'react'
import { AiAssistantsPage } from './features/account/pages/ai-assistants-page'
import { AuditLogPage } from './features/account/pages/audit-log-page'
import { SignInPage } from './features/account/pages/sign-in-page'
import type { User } from './features/account/types'
import { NewProductPage } from './features/catalog/pages/new-product-page'
import { ProductPage } from './features/catalog/pages/product-page'
import { ProductTypesPage } from './features/catalog/pages/product-types-page'
import { ConfigurationPage } from './features/configuration/pages/configuration-page'
import { DraftPage } from './features/configuration/pages/draft-page'
import { QuickStartPage } from './features/configuration/pages/quick-start-page'
import { SettingsPage } from './features/configuration/pages/settings-page'
import { VersionPage } from './features/configuration/pages/version-page'
import { CountPage } from './features/inventory/pages/count-page'
import { CountsPage } from './features/inventory/pages/counts-page'
import { LedgerPage } from './features/inventory/pages/ledger-page'
import { ReceivePage } from './features/inventory/pages/receive-page'
import { StockPage } from './features/inventory/pages/stock-page'
import { SuppliersPage } from './features/inventory/pages/suppliers-page'
import { WriteOffPage } from './features/inventory/pages/write-off-page'
import { OrderPage } from './features/orders/pages/order-page'
import { OrdersPage } from './features/orders/pages/orders-page'
import { ReceiptPage } from './features/orders/pages/receipt-page'
import { SellPage } from './features/orders/pages/sell-page'
import { CashPage } from './features/payments/pages/cash-page'
import { ShiftPage } from './features/payments/pages/shift-page'
import { api, ApiError, signedOutEvent } from './shared/api/client'
import { setShopFormat, shopName, type Shop } from './shared/lib/format'
import { UserIdContext } from './shared/hooks/use-safe-submit'
import { ErrorBoundary } from './shared/ui/error-boundary'
import { ErrorBox } from './shared/ui/error-box'

const pages = [
  ['stock', 'Stock'],
  ['sell', 'Sell'],
  ['cash', 'Cash shifts'],
  ['orders', 'Orders'],
  ['receive', 'Receive goods'],
  ['write-off', 'Damaged or lost'],
  ['count', 'Count stock'],
  ['ledger', 'Stock ledger'],
  ['suppliers', 'Suppliers'],
  ['new-product', 'New product'],
  ['product-types', 'Product types'],
  ['quick-start', 'Quick start'],
  ['settings', 'Shop settings'],
  ['configuration', 'Configuration'],
  ['ai-assistants', 'AI assistants'],
  ['audit-log', 'Audit log'],
] as const

function usePath() {
  const read = () => window.location.hash.replace(/^#\/?/, '') || 'stock'
  const [path, setPath] = useState(read)
  useEffect(() => {
    const update = () => setPath(read())
    window.addEventListener('hashchange', update)
    return () => window.removeEventListener('hashchange', update)
  }, [])
  return path.split('/')
}

function Page({ path }: { path: string[] }) {
  const [name, id, item] = path
  switch (name) {
    case 'configuration':
      if (id === 'drafts' && item) return <DraftPage key={item} id={item} />
      if (id === 'versions' && item) return <VersionPage key={item} number={item} />
      return <ConfigurationPage />
    case 'ai-assistants':
      return <AiAssistantsPage />
    case 'audit-log':
      return <AuditLogPage />
    case 'settings':
      return <SettingsPage />
    case 'quick-start':
      return <QuickStartPage />
    case 'cash':
      return id ? <ShiftPage key={id} id={id} /> : <CashPage />
    case 'suppliers':
      return <SuppliersPage />
    case 'write-off':
      return <WriteOffPage />
    case 'count':
      return id ? <CountPage key={id} id={id} /> : <CountsPage />
    case 'products':
      return <ProductPage key={id} id={id ?? ''} />
    case 'receipt':
      return <ReceiptPage key={id} id={id ?? ''} />
    case 'stock':
      return <StockPage />
    case 'sell':
      return <SellPage />
    case 'receive':
      return <ReceivePage />
    case 'orders':
      return id ? <OrderPage key={id} id={id} /> : <OrdersPage />
    case 'ledger':
      return <LedgerPage />
    case 'new-product':
      return <NewProductPage />
    case 'product-types':
      return <ProductTypesPage />
    default:
      return <p>This page does not exist.</p>
  }
}

/** undefined while loading, null when nobody is signed in. */
function useUser() {
  const [user, setUser] = useState<User | null>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    const signedOut = () => setUser(null)
    window.addEventListener(signedOutEvent, signedOut)
    api.get<User>('/auth/me').then(setUser, (e: unknown) => {
      if (!(e instanceof ApiError && e.status === 401)) setError(e)
    })
    return () => window.removeEventListener(signedOutEvent, signedOut)
  }, [])
  return { user, setUser, error }
}

/** How the shop writes amounts. Read again on every page, because it can change with a published draft. */
function useShop(isSignedIn: boolean, page: string) {
  const [shop, setShop] = useState<Shop>()
  const [error, setError] = useState<unknown>()
  useEffect(() => {
    if (!isSignedIn) return
    api.get<Shop>('/shop').then((loaded) => {
      setShopFormat(loaded)
      document.title = shopName()
      setShop(loaded)
    }, setError)
  }, [isSignedIn, page])
  return { isReady: shop !== undefined, error }
}

export function App() {
  const path = usePath()
  const { user, setUser, error } = useUser()
  const shop = useShop(Boolean(user), path.join('/'))
  if (user === null) return <SignInPage onSignedIn={setUser} />
  if (!user || !shop.isReady) {
    const failure = error ?? shop.error
    return <main>{failure ? <ErrorBox error={failure} /> : <p>Loading…</p>}</main>
  }

  const signOut = () =>
    api.post('/auth/sign-out').then(
      () => setUser(null),
      (e: unknown) => alert(e instanceof Error ? e.message : 'Signing out failed.'),
    )

  return (
    <>
      <header>
        <strong>{shopName()}</strong>
        <nav aria-label="Main">
          {pages.map(([key, label]) => (
            <a key={key} href={`#/${key}`} aria-current={key === path[0] ? 'page' : undefined}>
              {label}
            </a>
          ))}
        </nav>
        <span>{user.email}</span>
        <button type="button" className="secondary" onClick={() => void signOut()}>
          Sign out
        </button>
      </header>
      <main>
        <UserIdContext value={user.id}>
          <ErrorBoundary key={path.join('/')}>
            <Page key={user.id} path={path} />
          </ErrorBoundary>
        </UserIdContext>
      </main>
    </>
  )
}
