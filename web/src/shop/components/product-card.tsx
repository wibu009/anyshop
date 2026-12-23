import { ProductPicture } from './picture'
import { Link } from '../router'
import { useShop } from '../shop-context'
import type { ProductSummary } from '../types'
import { formatMoney, shopCurrency } from '../../shared/lib/format'

export function PriceRange({ price, priceTo }: { price: string; priceTo: string }) {
  return (
    <span className="price">
      {price !== priceTo && <span className="from">from </span>}
      {formatMoney(price, shopCurrency())}
    </span>
  )
}

export function ProductCard({ product }: { product: ProductSummary }) {
  const { theme } = useShop().front
  const second = theme.hover === 'swap' ? product.imageIds[1] : undefined
  return (
    <article className="product-card">
      <Link href={`/product/${product.slug}`}>
        <span className="card-picture">
          <ProductPicture id={product.imageIds[0]} name={product.name} />
          {second && (
            <span className="second-picture">
              <ProductPicture id={second} name={product.name} />
            </span>
          )}
          {!product.isInStock && <span className="badge">Sold out</span>}
        </span>
        <span className="card-text">
          {theme.showType === true && <span className="kind">{product.kind}</span>}
          <span className="name">{product.name}</span>
          <PriceRange price={product.price} priceTo={product.priceTo} />
        </span>
      </Link>
    </article>
  )
}
