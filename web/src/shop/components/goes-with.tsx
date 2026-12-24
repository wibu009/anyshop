import { ProductGrid } from './product-grid'
import type { ProductList } from '../types'
import { useLoad } from '../../shared/hooks/use-load'

const most = 5
const list = (ids: string[]) => ids.map((id) => `variant=${id}`).join('&')

/** Products that other customers bought together with these. If nobody knows yet, products of the same kind. */
export function GoesWith({ variantIds, kind, hide }: { variantIds: string[]; kind?: string; hide?: string }) {
  const goesWith = useLoad<string[]>(`/web-shop/goes-with?${list(variantIds.slice(0, 20))}`)
  if (!goesWith.data) return null
  const ids = goesWith.data
  const query = ids.length >= 2 ? list(ids) : kind && `kind=${encodeURIComponent(kind)}`
  return query ? <Offers key={query} query={query} isBought={ids.length >= 2} hide={hide} /> : null
}

function Offers({ query, isBought, hide }: { query: string; isBought: boolean; hide?: string }) {
  const { data } = useLoad<ProductList>(`/web-shop/products?${query}&size=12&inStock=true`)
  const products = data?.products.filter((p) => p.slug !== hide).slice(0, most) ?? []
  if (products.length < 2) return null
  const title = isBought ? 'Often bought together' : 'More like this'
  return (
    <section className="related" aria-label={title}>
      <h2>{title}</h2>
      <ProductGrid products={products} layout="scroll" />
    </section>
  )
}
