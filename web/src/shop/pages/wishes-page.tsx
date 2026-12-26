import { useEffect, useState } from 'react'
import { useAccount, useWishes } from '../account'
import { ProductCard } from '../components/product-card'
import { Link } from '../router'
import type { ProductList } from '../types'
import { useTitle } from '../use-title'
import { api } from '../../shared/api/client'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

/** What a customer wants to remember. */
export function WishesPage() {
  const wishes = useWishes()
  const account = useAccount()
  const [list, setList] = useState<ProductList>()
  const [error, setError] = useState<unknown>()
  // Only what was there at first is loaded, so a product does not jump away under the finger that takes the heart off.
  const [asked, setAsked] = useState<string[]>()
  if (!asked && account !== undefined) setAsked(wishes)
  useEffect(() => {
    if (!asked) return
    if (asked.length === 0) return setList({ total: 0, products: [] })
    api.get<ProductList>(`/web-shop/products?size=48&${asked.slice(0, 48).map((id) => `product=${id}`).join('&')}`).then(setList, setError)
  }, [asked])
  useTitle(t('Wish list'))
  return (
    <div className="inner wishes-page">
      <h1>{t('Wish list')}</h1>
      {account === null && <p className="muted">{t('It is only in this browser. {link}, and you find it everywhere.', { link: <Link href="/account">{t('Sign in')}</Link> })}</p>}
      <ErrorBox error={error} />
      {list?.products.length === 0 && (
        <p>
          {t('Nothing is here yet. Tap the heart next to a product to remember it.')} <Link href="/products">{t('Look around')}</Link>
        </p>
      )}
      <div className="product-grid" data-columns={4}>
        {list && [...list.products].sort((a, b) => asked!.indexOf(a.id) - asked!.indexOf(b.id)).map((product) => <ProductCard key={product.id} product={product} />)}
      </div>
    </div>
  )
}
