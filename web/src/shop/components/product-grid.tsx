import { ProductCard } from './product-card'
import type { ProductSummary } from '../types'

export function ProductGrid({ products, layout }: { products: ProductSummary[]; layout: string }) {
  return (
    <div className="product-grid" data-layout={layout}>
      {products.map((product) => (
        <ProductCard key={product.slug} product={product} />
      ))}
    </div>
  )
}
