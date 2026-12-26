import { isDivided, signOf, type Unit } from '../../shared/lib/units'
import { useState } from 'react'
import { Icon } from './icon'
import { ProductPicture } from './picture'
import { Stars } from './stars'
import { WishButton } from './wish-button'
import { addToCart } from '../cart'
import { rememberProduct } from '../known-products'
import { Link } from '../router'
import { useShop } from '../shop-context'
import { prepareTransition } from '../transition'
import type { ProductSummary } from '../types'
import { percentOff } from '../../shared/lib/amounts'
import { formatMoney, shopCurrency } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

export function PriceRange({ price, priceTo, regularPrice, unit }: { price: string; priceTo: string; regularPrice?: string | null; unit?: Unit }) {
  return (
    <span className="price">
      {price !== priceTo && <span className="from">{t('from')}{' '}</span>}
      {formatMoney(price, shopCurrency())}
      {isDivided(unit) && <span className="from"> / {signOf(unit)}</span>}
      {regularPrice && (
        <>
          {' '}
          <span className="hidden">{t('instead of')}</span> <s>{formatMoney(regularPrice, shopCurrency())}</s>
        </>
      )}
    </span>
  )
}

/** For products without a choice. All others need their page. */
function QuickAdd({ product }: { product: ProductSummary }) {
  const [added, setAdded] = useState(0)
  // Nobody knows how much of what is weighed somebody wants. Its page asks.
  if (!product.variantId || !product.isInStock || isDivided(product.unit)) return null
  const { variantId, slug, name, imageIds } = product
  return (
    <>
    <span className="hidden" role="status">
      {added > 0 && t('{name} is in the cart.', { name })}
    </span>
    <button
      type="button"
      className="quick-add"
      aria-label={t('Put {name} into the cart', { name })}
      data-added={added > 0}
      onClick={() => {
        addToCart({ variantId, slug, name, options: '', imageId: imageIds[0] ?? null, quantity: 1, unit: product.unit })
        setAdded((n) => n + 1)
      }}
    >
      <Icon key={added} name={added > 0 ? 'check' : 'plus'} />
    </button>
    </>
  )
}

export function ProductCard({ product }: { product: ProductSummary }) {
  const { theme } = useShop().front
  const second = theme.hover === 'swap' ? product.imageIds[1] : undefined
  return (
    <article className="product-card" data-sold-out={!product.isInStock && !product.isPreorder}>
      <Link
        href={`/product/${product.slug}`}
        onClick={(e) => {
          rememberProduct(product)
          prepareTransition(e.currentTarget.querySelector('.picture'))
        }}
      >
        <span className="card-picture">
          <ProductPicture id={product.imageIds[0]} name={product.name} />
          {second && (
            <span className="second-picture">
              <ProductPicture id={second} name={product.name} />
            </span>
          )}
          {!product.isInStock && <span className="badge">{product.isPreorder ? t('Order in advance') : t('Sold out')}</span>}
          {product.isInStock && product.regularPrice && percentOff(product.price, product.regularPrice) > 0 && <span className="badge sale">−{percentOff(product.price, product.regularPrice)}%</span>}
        </span>
        <span className="card-text">
          {theme.showType === true && <span className="kind">{product.kind}</span>}
          <span className="name">{product.name}</span>
          {product.rating && <Stars average={product.rating.average} count={product.rating.count} />}
          <PriceRange price={product.price} priceTo={product.priceTo} regularPrice={product.regularPrice} unit={product.unit} />
        </span>
      </Link>
      <WishButton productId={product.id} name={product.name} />
      {theme.quickAdd === true && <QuickAdd product={product} />}
    </article>
  )
}
