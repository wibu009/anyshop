import { ProductCard } from './product-card'
import type { ProductSummary } from '../types'

/** Keeps the place while the products are on their way, so nothing jumps. */
export function GridSkeleton({ count, layout }: { count: number; layout: string }) {
  return (
    <div className="product-grid skeleton" data-layout={layout} aria-hidden="true">
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="product-card">
          <span className="picture" />
          <span className="bar" />
          <span className="bar short" />
        </div>
      ))}
    </div>
  )
}

export function ProductGrid({ products, layout }: { products: ProductSummary[]; layout: string }) {
  return (
    <div className="product-grid" data-layout={layout}>
      {products.map((product) => (
        <ProductCard key={product.slug} product={product} />
      ))}
    </div>
  )
}
