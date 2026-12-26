import { forgetPersonalRequests } from '../shared/hooks/use-safe-submit'
import { useCallback, useEffect, useRef, useState } from 'react'
import { GoTo, PageTabs, Rail } from './menu'
import { Sign } from './sign'
import { HomePage } from './pages/home-page'
import { AuthenticatorSection } from '../features/account/authenticator-section'
import { PasskeySection } from '../features/account/passkey-section'
import { NewPasswordForm } from '../features/account/new-password-form'
import { AccountWorkPage } from '../features/account/pages/account-work-page'
import { AccountPage } from '../features/account/pages/account-page'
import { InvoicesPage } from '../features/accounting/pages/invoices-page'
import { BooksPage } from '../features/accounting/pages/books-page'
import { ExpensesPage } from '../features/accounting/pages/expenses-page'
import { MoneyPage } from '../features/accounting/pages/money-page'
import { AiPage } from '../features/account/pages/ai-page'
import { AuditLogPage } from '../features/account/pages/audit-log-page'
import { CancelChangePage } from '../features/account/pages/cancel-change-page'
import { RolesPage } from '../features/account/pages/roles-page'
import { SecurityPage } from '../features/account/pages/security-page'
import { SignInPage } from '../features/account/pages/sign-in-page'
import { StaffPage } from '../features/account/pages/staff-page'
import type { User } from '../features/account/types'
import { UserContext } from '../features/account/user-context'
import { CategoriesPage } from '../features/catalog/pages/categories-page'
import { ImportPage } from '../features/catalog/pages/import-page'
import { LabelsPage } from '../features/catalog/pages/labels-page'
import { NewProductPage } from '../features/catalog/pages/new-product-page'
import { ProductPage } from '../features/catalog/pages/product-page'
import { ProductTypesPage } from '../features/catalog/pages/product-types-page'
import { ConfigurationPage } from '../features/configuration/pages/configuration-page'
import { DraftPage } from '../features/configuration/pages/draft-page'
import { QuickStartPage } from '../features/configuration/pages/quick-start-page'
import { SettingsPage } from '../features/configuration/pages/settings-page'
import { VersionPage } from '../features/configuration/pages/version-page'
import { DesignPage } from '../features/design/pages/design-page'
import { PicturesPage } from '../features/design/pages/pictures-page'
import { CountPage } from '../features/inventory/pages/count-page'
import { CountsPage } from '../features/inventory/pages/counts-page'
import { LedgerPage } from '../features/inventory/pages/ledger-page'
import { ReceivePage } from '../features/inventory/pages/receive-page'
import { StockPage } from '../features/inventory/pages/stock-page'
import { SendBackPage } from '../features/inventory/pages/send-back-page'
import { SupplierPage } from '../features/inventory/pages/supplier-page'
import { SuppliersPage } from '../features/inventory/pages/suppliers-page'
import { CarriersPage } from '../features/online/pages/carriers-page'
import { MarketplacesPage } from '../features/online/pages/marketplaces-page'
import { DeliveriesPage } from '../features/online/pages/deliveries-page'
import { LocationsPage } from '../features/inventory/pages/locations-page'
import { TransfersPage } from '../features/inventory/pages/transfers-page'
import { WriteOffPage } from '../features/inventory/pages/write-off-page'
import { OfflineSalesPage } from '../features/offline/pages/offline-sales-page'
import { TillPage } from '../features/offline/pages/till-page'
import { canSellOffline, hasUnansweredSale, TillContext, useTill, useTillState } from '../features/offline/use-till'
import { DeliveryCashPage } from '../features/online/pages/delivery-cash-page'
import { NewOrderPage } from '../features/online/pages/new-order-page'
import { OnlineOrdersPage } from '../features/online/pages/online-orders-page'
import { WebShopPage } from '../features/online/pages/web-shop-page'
import { ReorderPage } from '../features/inventory/pages/reorder-page'
import { GatewaysPage } from '../features/payments/pages/gateways-page'
import { OrderPage } from '../features/orders/pages/order-page'
import { OrdersPage } from '../features/orders/pages/orders-page'
import { RepairPage } from '../features/repairs/pages/repair-page'
import { RepairsPage } from '../features/repairs/pages/repairs-page'
import { ReviewsPage } from '../features/customers/pages/reviews-page'
import { GroupsPage } from '../features/customers/pages/groups-page'
import { ReceiptPage } from '../features/orders/pages/receipt-page'
import { CustomerPage } from '../features/customers/pages/customer-page'
import { CustomersPage } from '../features/customers/pages/customers-page'
import { PayPage } from '../features/customers/pages/pay-page'
import { ExpiryPage } from '../features/inventory/pages/expiry-page'
import { ReportsPage } from '../features/reports/pages/reports-page'
import { RulesPage } from '../features/orders/pages/rules-page'
import { GiftCardsPage } from '../features/payments/pages/gift-cards-page'
import { TableCodesPage } from '../features/orders/pages/table-codes-page'
import { ToMakePage } from '../features/orders/pages/to-make-page'
import { SellPage } from '../features/orders/pages/sell-page'
import { CashPage } from '../features/payments/pages/cash-page'
import { ShiftPage } from '../features/payments/pages/shift-page'
import { accountChangedEvent, api, ApiError, NoAnswerError, noAnswerEvent, signedOutEvent } from '../shared/api/client'
import { setShopFormat, shopName, type Shop } from '../shared/lib/format'
import { UserIdContext } from '../shared/hooks/use-safe-submit'
import { ErrorBoundary } from '../shared/ui/error-boundary'
import { ErrorBox } from '../shared/ui/error-box'
import { t } from '../shared/i18n/t'
import { Comfort } from './comfort'

function usePath() {
  const read = () => window.location.hash.replace(/^#\/?/, '') || 'home'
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
    case 'new-order':
      return <NewOrderPage />
    case 'online-orders':
      return <OnlineOrdersPage />
    case 'delivery-cash':
      return <DeliveryCashPage />
    case 'web-shop':
      return <WebShopPage />
    case 'design':
      return <DesignPage key={id} draftId={id} />
    case 'pictures':
      return <PicturesPage />
    case 'till':
      return <TillPage />
    case 'offline-sales':
      return <OfflineSalesPage />
    case 'home':
      return <HomePage />
    case 'reports':
      return <ReportsPage />
    case 'invoices':
      return <InvoicesPage />
    case 'books':
      return <BooksPage />
    case 'expenses':
      return <ExpensesPage />
    case 'customers':
      return id ? <CustomerPage key={id} id={id} /> : <CustomersPage />
    case 'reviews':
      return <ReviewsPage />
    case 'customer-groups':
      return <GroupsPage />
    case 'pay':
      return id ? <PayPage key={id} id={id} /> : <CustomersPage />
    case 'categories':
      return <CategoriesPage />
    case 'import':
      return <ImportPage />
    case 'labels':
      return <LabelsPage key={id} chosen={id} />
    case 'money':
      return <MoneyPage />
    case 'expiry':
      return <ExpiryPage />
    case 'reorder':
      return <ReorderPage />
    case 'ai':
    // The addresses in older messages.
    case 'ai-workers':
    case 'ai-assistants':
    case 'ai-employees':
      return <AiPage />
    case 'gateways':
      return <GatewaysPage />
    case 'account':
      return <AccountPage onChanged={onAccountChanged} />
    case 'staff':
      return id ? <AccountWorkPage key={id} id={id} /> : <StaffPage />
    case 'roles':
      return <RolesPage />
    case 'security':
      return <SecurityPage onAccountChanged={onAccountChanged} />
    case 'audit-log':
      return <AuditLogPage />
    case 'rules':
      return <RulesPage />
    case 'settings':
      return <SettingsPage />
    case 'quick-start':
      return <QuickStartPage />
    case 'cash':
      return id ? <ShiftPage key={id} id={id} /> : <CashPage />
    case 'suppliers':
      return <SuppliersPage />
    case 'supplier':
      return id ? <SupplierPage key={id} id={id} /> : <SuppliersPage />
    case 'send-back':
      return <SendBackPage />
    case 'deliveries':
      return <DeliveriesPage />
    case 'marketplaces':
      return <MarketplacesPage />
    case 'carriers':
      return <CarriersPage />
    case 'transfers':
      return <TransfersPage />
    case 'locations':
      return <LocationsPage />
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
    case 'gift-cards':
      return <GiftCardsPage />
    case 'table-codes':
      return <TableCodesPage />
    case 'to-make':
      return <ToMakePage />
    case 'sell':
      return <SellPage key={id} repairId={id} />
    case 'repairs':
      return id ? <RepairPage key={id} id={id} /> : <RepairsPage />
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
      return <p>{t('This page does not exist.')}</p>
  }
}

/** A till has to know quickly that the server is away. */
const connectionCheck = 6_000

/**
 * undefined while loading, null when nobody is signed in. Read again on every page, because the owner may have changed
 * the role, or a passkey was added on another device.
 */
function useSession(page: string) {
  const [user, setUser] = useState<User | null>()
  const [error, setError] = useState<unknown>()
  const [isConnected, setIsConnected] = useState(true)
  // A late answer from before the connection was lost must not say that it is there.
  const losses = useRef(0)
  const reload = useCallback(async () => {
    const before = losses.current
    try {
      const found = await api.get<User>('/auth/me', connectionCheck)
      if (before !== losses.current) return
      // Whoever worked in this tab before may have left details of customers.
      forgetPersonalRequests(found.id)
      setUser(found)
      setError(undefined)
      setIsConnected(true)
    } catch (e) {
      if (e instanceof NoAnswerError) losses.current++
      setIsConnected(!(e instanceof NoAnswerError))
      throw e
    }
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
  useEffect(() => {
    // The browser notices a lost cable at once. A server that is away shows up with the next request.
    window.addEventListener('offline', refresh)
    window.addEventListener('online', refresh)
    // While there is a connection, a request without an answer is a reason to look. Without one, look again and again.
    if (isConnected) window.addEventListener(noAnswerEvent, refresh)
    const timer = setInterval(refresh, isConnected ? 60_000 : 10_000)
    return () => {
      window.removeEventListener('offline', refresh)
      window.removeEventListener('online', refresh)
      window.removeEventListener(noAnswerEvent, refresh)
      clearInterval(timer)
    }
  }, [refresh, isConnected])
  return { user, setUser, reload, error, isConnected }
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

/** What has to be known on every page of this browser. */
function TillNotice({ page }: { page?: string }) {
  const till = useTill()
  if (page === 'till') return null
  return (
    <>
      {!till.isConnected && (
        <p className="warning" role="status">
          {t('There is no connection to the server. {till}', { till: canSellOffline(till) && <a href="#/till">{t('Go on selling without it')}</a> })}
          {till.remembered && hasUnansweredSale(till.remembered.user.id) && ' ' + t('Do not enter your last sale again: it may be saved.')}
        </p>
      )}
      {till.sales.length > 0 && (
        <p className="warning">
          {t('{part} only in this browser and not sent yet. {link}', { part: till.sales.length === 1 ? t('One sale is') : t('{sales} sales are', { sales: till.sales.length }), link: <a href="#/till">{t('Look at it')}</a> })}
        </p>
      )}
    </>
  )
}

/** The application was opened without a connection. It can only sell. */
function OfflineApp({ onLeave }: { onLeave: () => void }) {
  const { remembered, isConnected } = useTill()
  if (!remembered) return null
  setShopFormat(remembered.shop)
  return (
    <main className="till-only">
      {!isConnected && (
        <p className="warning no-print" role="status">
          {t('There is no connection to the server. Everything else comes back with it.')}
        </p>
      )}
      <UserContext value={remembered.user}>
        <ErrorBoundary>
          <TillPage onLeave={onLeave} />
          <Comfort />
        </ErrorBoundary>
      </UserContext>
    </main>
  )
}

export function App() {
  const path = usePath()
  const { user, setUser, reload, error, isConnected } = useSession(path.join('/'))
  const till = useTillState(user, isConnected)
  const shop = useShop(Boolean(user), path.join('/'))
  // It stays until the person leaves it, so a cart does not disappear when the connection comes back.
  const [isOfflineApp, setIsOfflineApp] = useState(false)
  // The account is complete as soon as the app is added, but nobody can show the recovery codes again.
  const [isShowingCodes, setIsShowingCodes] = useState(false)
  if (!isOfflineApp && !user && !isConnected && canSellOffline(till)) setIsOfflineApp(true)
  if (path[0] === 'cancel-change') return <CancelChangePage key={path[1]} token={path[1] ?? ''} />
  if (isOfflineApp && till.remembered) {
    return (
      <TillContext value={till}>
        <OfflineApp onLeave={() => setIsOfflineApp(false)} />
      </TillContext>
    )
  }
  if (user === null) {
    return (
      <>
        {till.sales.length > 0 && (
          <p className="warning alone-notice" role="status">
            {t('{part} only in this browser. Sign in, and they are sent.', { part: till.sales.length === 1 ? t('One sale is') : t('{sales} sales are', { sales: till.sales.length }) })}
          </p>
        )}
        <SignInPage onSignedIn={reload} />
        <Comfort />
      </>
    )
  }
  if (!user || !shop.isReady) {
    const failure = error ?? shop.error
    return <main className="alone">{failure ? <ErrorBox error={failure} /> : <p>{t('Loading…')}</p>}</main>
  }

  const signOut = () =>
    api.post('/auth/sign-out').then(
      () => (setUser(null), setIsShowingCodes(false), forgetPersonalRequests(), void till.forgetUser()),
      (e: unknown) => alert(e instanceof Error ? e.message : t('Signing out failed.')),
    )

  if (user.mustChangePassword) {
    return (
      <main className="alone">
        <UserContext value={user}>
          <h1>{t('Welcome, {name}', { name: user.name })}</h1>
          <p>{t('Choose your own password first. After that, you can start working.')}</p>
          <NewPasswordForm onChanged={() => void reload()} />
        </UserContext>
        <button type="button" className="secondary" onClick={() => void signOut()}>
          {t('Sign out')}
        </button>
      </main>
    )
  }

  if (user.mustAddSecondStep || isShowingCodes) {
    return (
      <main className="alone wide">
        <UserContext value={user}>
          <h1>{t('One more step, {name}', { name: user.name })}</h1>
          <p>{t('Your role needs more than a password. Add a passkey, or an authenticator app if this device has no passkeys. After that, you can go on working.')}</p>
          <PasskeySection onChanged={reload} />
          <AuthenticatorSection onChanged={reload} onShowingCodes={setIsShowingCodes} />
        </UserContext>
        <p>
          <button type="button" className="secondary" onClick={() => void signOut()}>
            {t('Sign out')}
          </button>
        </p>
      </main>
    )
  }

  return (
    <div className="frame">
      <header className="rail">
        <a className="mark" href="#/home" aria-label={shopName()} title={shopName()}>
          <span aria-hidden="true">{[...shopName()][0]?.toUpperCase()}</span>
          <span>{shopName()}</span>
        </a>
        <Rail user={user} current={path[0]} />
      </header>
      <div className="desk">
        <div className="top">
          <PageTabs user={user} current={path[0]} />
          <GoTo user={user} />
          <Comfort />
          <details
            className="who"
            key={path.join('/')}
            onKeyDown={(e) => e.key === 'Escape' && e.currentTarget.removeAttribute('open')}
            onBlur={(e) => !e.currentTarget.contains(e.relatedTarget) && e.relatedTarget && e.currentTarget.removeAttribute('open')}
          >
            <summary aria-label={t('Your account')}>
              <span className="face" aria-hidden="true">{[...user.name][0]?.toUpperCase()}</span>
            </summary>
            <div>
              <strong>{user.name}</strong>
              <span>{user.email}</span>
              <Comfort />
              <a href="#/account">{t('My account and display')}</a>
              <button type="button" className="plain" onClick={() => void signOut()}>
                <Sign name="out" />{' '}{t('Sign out')}
              </button>
            </div>
          </details>
        </div>
        <main data-page={path[0]}>
          <UserContext value={user}>
            <UserIdContext value={user.id}>
              {user.isOwner && user.type === 'Human' && !user.hasPasskey && path[0] === 'home' && (
                <p className="warning">
                  {t('Your account has only a password, so whoever learns it owns the shop. {link}.', { link: <a href="#/account">{t('Add a passkey')}</a> })}
                </p>
              )}
              {user.stoppedAt && path[0] !== 'security' && (
                <p className="warning" role="status">
                  {t('The owner has stopped refunds, prices and settings, because something may be wrong. Selling goes on.')}{' '}
                  {user.isOwner && user.type === 'Human' && <a href="#/security">{t('What to do now')}</a>}
                </p>
              )}
              <TillContext value={till}>
                <TillNotice page={path[0]} />
                <ErrorBoundary key={path.join('/')}>
                  <Page key={user.id} path={path} onAccountChanged={reload} />
                </ErrorBoundary>
              </TillContext>
            </UserIdContext>
          </UserContext>
        </main>
      </div>
    </div>
  )
}
