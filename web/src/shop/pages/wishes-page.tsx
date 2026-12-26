import { useEffect, useState } from 'react'
import { useAccount, useWishes } from '../account'
import { ProductCard } from '../components/product-card'
import { Link } from '../router'
import type { ProductList } from '../types'
import { isPreview } from '../preview'
import { useTitle } from '../use-title'
import { api } from '../../shared/api/client'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

const pageSize = 48

/** What a customer wants to remember. */
export function WishesPage() {
  const wishes = useWishes()
  const account = useAccount()
  const [products, setProducts] = useState<ProductList['products']>()
  const [shown, setShown] = useState(pageSize)
  const [error, setError] = useState<unknown>()
  // Only what was there at first is loaded, so a product does not jump away under the finger that takes the heart off.
  const [asked, setAsked] = useState<string[]>()
  // In the preview of the design, nobody is signed in and nobody asks.
  if (!asked && (account !== undefined || isPreview)) setAsked(wishes)
  useEffect(() => {
    if (!asked) return
    const page = asked.slice(shown - pageSize, shown)
    if (page.length === 0) return setProducts((all) => all ?? [])
    let current = true
    api.get<ProductList>(`/web-shop/products?size=${pageSize}&${page.map((id) => `product=${id}`).join('&')}`).then(
      (found) => current && setProducts((all) => [...(all ?? []), ...found.products.sort((a, b) => page.indexOf(a.id) - page.indexOf(b.id))].filter((p, i, list) => list.findIndex((other) => other.id === p.id) === i)),
      (e: unknown) => current && setError(e),
    )
    return () => {
      current = false
    }
  }, [asked, shown])
  useEffect(() => {
    // Without an answer about the account, what this browser remembers is better than nothing.
    if (account !== undefined || isPreview) return
    const timer = setTimeout(() => setAsked((all) => all ?? wishes), 5000)
    return () => clearTimeout(timer)
  }, [account, wishes])
  useTitle(t('Wish list'))
  return (
    <div className="inner wishes-page">
      <h1>{t('Wish list')}</h1>
      {account === null && <p className="muted">{t('It is only in this browser. {link}, and you find it everywhere.', { link: <Link href="/account">{t('Sign in')}</Link> })}</p>}
      <ErrorBox error={error} />
      {products?.length === 0 && (
        <p>
          {t('Nothing is here yet. Tap the heart next to a product to remember it.')} <Link href="/products">{t('Look around')}</Link>
        </p>
      )}
      <div className="product-grid" data-columns={4}>
        {products?.map((product) => <ProductCard key={product.id} product={product} />)}
      </div>
      {asked && asked.length > shown && (
        <p>
          <button type="button" className="button second" onClick={() => setShown((n) => n + pageSize)}>
            {t('Show more')}
          </button>
        </p>
      )}
    </div>
  )
}
