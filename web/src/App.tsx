import { useEffect, useState } from 'react'
import { api, ApiError, signedOutEvent, type User } from './api'
import { UserIdContext } from './hooks'
import { LedgerPage } from './pages/LedgerPage'
import { NewProductPage } from './pages/NewProductPage'
import { OrderPage } from './pages/OrderPage'
import { OrdersPage } from './pages/OrdersPage'
import { ProductTypesPage } from './pages/ProductTypesPage'
import { ReceivePage } from './pages/ReceivePage'
import { SellPage } from './pages/SellPage'
import { SignInPage } from './pages/SignInPage'
import { StockPage } from './pages/StockPage'
import { ErrorBox } from './ui'

const pages = [
  ['stock', 'Stock'],
  ['sell', 'Sell'],
  ['receive', 'Receive goods'],
  ['orders', 'Orders'],
  ['ledger', 'Stock ledger'],
  ['new-product', 'New product'],
  ['product-types', 'Product types'],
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

function Page({ name, id }: { name?: string; id?: string }) {
  switch (name) {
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

export function App() {
  const [name, id] = usePath()
  const { user, setUser, error } = useUser()
  if (user === null) return <SignInPage onSignedIn={setUser} />
  if (!user) return <main>{error ? <ErrorBox error={error} /> : <p>Loading…</p>}</main>

  const signOut = () =>
    api.post('/auth/sign-out').then(
      () => setUser(null),
      (e: unknown) => alert(e instanceof Error ? e.message : 'Signing out failed.'),
    )

  return (
    <>
      <header>
        <strong>AnyShop</strong>
        <nav aria-label="Main">
          {pages.map(([key, label]) => (
            <a key={key} href={`#/${key}`} aria-current={key === name ? 'page' : undefined}>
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
          <Page key={user.id} name={name} id={id} />
        </UserIdContext>
      </main>
    </>
  )
}
