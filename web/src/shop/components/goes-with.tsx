import type { ReactNode } from 'react'
import { ProductGrid } from './product-grid'
import type { ProductList } from '../types'
import { useLoad } from '../../shared/hooks/use-load'
import { t } from '../../shared/i18n/t'

const most = 5
const list = (ids: string[]) => ids.map((id) => `variant=${id}`).join('&')

interface Props {
  variantIds: string[]
  kind?: string
  /** What the customer already looks at. */
  hide: string[]
}

/** Products that other customers bought together with these. If nobody knows yet, products of the same kind. */
export function GoesWith(props: Props) {
  const { data } = useLoad<string[]>(`/web-shop/goes-with?${list(props.variantIds.slice(0, 20))}`)
  if (!data) return null
  const others = props.kind ? <Offers key={props.kind} title={t('More like this')} query={`kind=${encodeURIComponent(props.kind)}`} hide={props.hide} /> : null
  return data.length < 2 ? others : <Offers key={data.join()} title={t('Often bought together')} query={list(data)} hide={props.hide} otherwise={others} />
}

function Offers({ title, query, hide, otherwise }: { title: string; query: string; hide: string[]; otherwise?: ReactNode }) {
  const { data } = useLoad<ProductList>(`/web-shop/products?${query}&size=24&inStock=true`)
  if (!data) return null
  const products = data.products.filter((p) => !hide.includes(p.slug)).slice(0, most)
  if (products.length < 2) return otherwise
  return (
    <section className="related" aria-label={title}>
      <h2>{title}</h2>
      <ProductGrid products={products} layout="scroll" />
    </section>
  )
}
