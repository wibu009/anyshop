import { useCallback, useEffect, useState } from 'react'
import { NewPasswordForm } from './features/account/new-password-form'
import { AccountPage } from './features/account/pages/account-page'
import { AiAssistantsPage } from './features/account/pages/ai-assistants-page'
import { AuditLogPage } from './features/account/pages/audit-log-page'
import { CancelChangePage } from './features/account/pages/cancel-change-page'
import { RolesPage } from './features/account/pages/roles-page'
import { SecurityPage } from './features/account/pages/security-page'
import { SignInPage } from './features/account/pages/sign-in-page'
import { StaffPage } from './features/account/pages/staff-page'
import type { User } from './features/account/types'
import { can, UserContext } from './features/account/user-context'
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
import { accountChangedEvent, api, ApiError, signedOutEvent } from './shared/api/client'
import { setShopFormat, shopName, type Shop } from './shared/lib/format'
import { UserIdContext } from './shared/hooks/use-safe-submit'
import { ErrorBoundary } from './shared/ui/error-boundary'
import { ErrorBox } from './shared/ui/error-box'

/** The menu shows what the person may use. The server checks every request again. */
const pages: [key: string, label: string, isShown: (user: User) => boolean][] = [
  ['stock', 'Stock', () => true],
  ['sell', 'Sell', (u) => can(u, 'Sell')],
  ['cash', 'Cash shifts', (u) => can(u, 'ManageCash')],
  ['orders', 'Orders', (u) => can(u, 'Sell', 'TakeReturns', 'ViewOrders')],
  ['receive', 'Receive goods', (u) => can(u, 'ReceiveGoods')],
  ['write-off', 'Damaged or lost', (u) => can(u, 'AdjustStock')],
  ['count', 'Count stock', (u) => can(u, 'AdjustStock')],
  ['ledger', 'Stock ledger', (u) => can(u, 'ViewLedger')],
  ['suppliers', 'Suppliers', (u) => can(u, 'ReceiveGoods')],
  ['new-product', 'New product', (u) => can(u, 'ManageProducts')],
  ['product-types', 'Product types', (u) => can(u, 'PrepareConfiguration')],
  ['quick-start', 'Quick start', (u) => can(u, 'PrepareConfiguration')],
  ['settings', 'Shop settings', (u) => can(u, 'PrepareConfiguration')],
  ['configuration', 'Configuration', (u) => can(u, 'PrepareConfiguration', 'PublishConfiguration')],
  ['staff', 'Staff', isOwnerInPerson],
  ['roles', 'Roles', isOwnerInPerson],
  ['security', 'Security', isOwnerInPerson],
  ['ai-assistants', 'AI assistants', isOwnerInPerson],
  ['audit-log', 'Audit log', (u) => can(u, 'ViewAuditLog')],
  ['account', 'My account', () => true],
]

/** An AI with the access of an owner does not manage people or security. */
function isOwnerInPerson(user: User) {
  return user.isOwner && user.type === 'Human'
}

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

function Page({ path, onAccountChanged }: { path: string[]; onAccountChanged: () => Promise<void> }) {
  const [name, id, item] = path
  switch (name) {
    case 'configuration':
      if (id === 'drafts' && item) return <DraftPage key={item} id={item} />
      if (id === 'versions' && item) return <VersionPage key={item} number={item} />
      return <ConfigurationPage />
    case 'account':
      return <AccountPage onChanged={onAccountChanged} />
    case 'staff':
      return <StaffPage />
    case 'roles':
      return <RolesPage />
    case 'security':
      return <SecurityPage />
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

/**
 * undefined while loading, null when nobody is signed in. Read again on every page, because the owner may have changed
 * the role, or a passkey was added on another device.
 */
function useSession(page: string) {
  const [user, setUser] = useState<User | null>()
  const [error, setError] = useState<unknown>()
  const reload = useCallback(async () => {
    setUser(await api.get<User>('/auth/me'))
    setError(undefined)
  }, [])
  const refresh = useCallback(
    () =>
      void reload().catch((e: unknown) => {
        if (!(e instanceof ApiError && e.status === 401)) setError(e)
      }),
    [reload],
  )
  useEffect(() => {
    const signedOut = () => setUser(null)
    window.addEventListener(signedOutEvent, signedOut)
    window.addEventListener(accountChangedEvent, refresh)
    return () => {
      window.removeEventListener(signedOutEvent, signedOut)
      window.removeEventListener(accountChangedEvent, refresh)
    }
  }, [refresh])
  useEffect(refresh, [refresh, page])
  return { user, setUser, reload, error }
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
  const { user, setUser, reload, error } = useSession(path.join('/'))
  const shop = useShop(Boolean(user), path.join('/'))
  if (path[0] === 'cancel-change') return <CancelChangePage key={path[1]} token={path[1] ?? ''} />
  if (user === null) return <SignInPage onSignedIn={reload} />
  if (!user || !shop.isReady) {
    const failure = error ?? shop.error
    return <main>{failure ? <ErrorBox error={failure} /> : <p>Loading…</p>}</main>
  }

  const signOut = () =>
    api.post('/auth/sign-out').then(
      () => setUser(null),
      (e: unknown) => alert(e instanceof Error ? e.message : 'Signing out failed.'),
    )

  if (user.mustChangePassword) {
    return (
      <main>
        <UserContext value={user}>
          <h1>Welcome, {user.name}</h1>
          <p>Choose your own password first. After that, you can start working.</p>
          <NewPasswordForm onChanged={() => void reload()} />
        </UserContext>
        <button type="button" className="secondary" onClick={() => void signOut()}>
          Sign out
        </button>
      </main>
    )
  }

  return (
    <>
      <header>
        <strong>{shopName()}</strong>
        <nav aria-label="Main">
          {pages.filter(([, , isShown]) => isShown(user)).map(([key, label]) => (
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
        <UserContext value={user}>
          <UserIdContext value={user.id}>
            {user.isOwner && user.type === 'Human' && !user.hasPasskey && path[0] !== 'account' && (
              <p className="warning">
                Your account has only a password, so whoever learns it owns the shop. <a href="#/account">Add a passkey</a>.
              </p>
            )}
            <ErrorBoundary key={path.join('/')}>
              <Page key={user.id} path={path} onAccountChanged={reload} />
            </ErrorBoundary>
          </UserIdContext>
        </UserContext>
      </main>
    </>
  )
}
