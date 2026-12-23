import { useEffect, useState } from 'react'
import { LedgerPage } from './pages/LedgerPage'
import { NewProductPage } from './pages/NewProductPage'
import { OrderPage } from './pages/OrderPage'
import { OrdersPage } from './pages/OrdersPage'
import { ProductTypesPage } from './pages/ProductTypesPage'
import { ReceivePage } from './pages/ReceivePage'
import { SellPage } from './pages/SellPage'
import { StockPage } from './pages/StockPage'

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

export function App() {
  const [name, id] = usePath()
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
      </header>
      <main>
        <Page name={name} id={id} />
      </main>
    </>
  )
}
