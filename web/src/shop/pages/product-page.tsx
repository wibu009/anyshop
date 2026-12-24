import { useState } from 'react'
import { NotFound } from './not-found'
import { addToCart } from '../cart'
import { ProductGrid } from '../components/product-grid'
import { knownProduct } from '../known-products'
import { ProductPicture } from '../components/picture'
import { PriceRange } from '../components/product-card'
import { RichText } from '../components/rich-text'
import { Link } from '../router'
import { useShop } from '../shop-context'
import type { Product, ProductList, ProductVariant } from '../types'
import { useTitle } from '../use-title'
import { ApiError } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, formatNumber, shopCurrency } from '../../shared/lib/format'

const few = 3

function Stock({ variant }: { variant: ProductVariant }) {
  const { theme } = useShop().front
  const left = Number(variant.available)
  if (left === 0) return <p className="stock none">Sold out</p>
  return <p className="stock">{theme.showStock === true && left <= few ? `Only ${left} left` : 'In stock'}</p>
}

function BuyForm({ product }: { product: Product }) {
  const { variants, options } = product
  const [chosen, setChosen] = useState<Record<string, string>>(() =>
    // What can only be one thing is chosen already.
    Object.fromEntries(options.filter((o) => o.values.length === 1).map((o) => [o.key, o.values[0]!])),
  )
  const [quantity, setQuantity] = useState(1)
  const [added, setAdded] = useState(0)
  const variant = variants.length === 1 ? variants[0] : variants.find((v) => options.every((o) => (v.options[o.key] ?? '') === (chosen[o.key] ?? '')))
  const missing = options.filter((o) => !chosen[o.key] && variants.some((v) => v.options[o.key]))
  const prices = variants.map((v) => v.price).sort((a, b) => Number(a) - Number(b))
  const most = Number(variant?.available ?? 0)
  // A value that leads to no variant with the other choices cannot be bought.
  const isPossible = (key: string, value: string) =>
    variants.some((v) => v.options[key] === value && options.every((o) => o.key === key || !chosen[o.key] || v.options[o.key] === chosen[o.key]))

  return (
    <form
      className="buy"
      onSubmit={(e) => {
        e.preventDefault()
        if (!variant || most === 0) return
        addToCart({
          variantId: variant.id,
          slug: product.slug,
          name: product.name,
          options: options.map((o) => variant.options[o.key]).filter(Boolean).join(', '),
          imageId: product.imageIds[0] ?? null,
          quantity: Math.min(quantity, most),
        })
        setAdded((n) => n + 1)
      }}
    >
      <p className="big-price">
        {variant ? formatMoney(variant.price, shopCurrency()) : <PriceRange price={prices[0] ?? '0'} priceTo={prices.at(-1) ?? '0'} />}
      </p>
      {options.map((option) => (
        <fieldset key={option.key} className="choices">
          <legend>
            {option.name}
            {chosen[option.key] && <span className="muted">: {chosen[option.key]}</span>}
          </legend>
          {option.values.map((value) => (
            <label key={value} data-impossible={!isPossible(option.key, value)}>
              <input
                type="radio"
                name={option.key}
                value={value}
                checked={chosen[option.key] === value}
                onChange={() => {
                  setChosen((all) => ({ ...all, [option.key]: value }))
                  setQuantity(1)
                }}
              />
              <span>{value}</span>
            </label>
          ))}
        </fieldset>
      ))}
      {variant && <Stock variant={variant} />}
      {!variant && missing.length === 0 && <p className="stock none">This combination does not exist. Choose another one.</p>}
      <div className="buy-row">
        {most > 1 && (
          <label className="amount">
            <span>Quantity</span>
            <select value={quantity} onChange={(e) => setQuantity(Number(e.target.value))}>
              {Array.from({ length: most }, (_, i) => (
                <option key={i} value={i + 1}>
                  {i + 1}
                </option>
              ))}
            </select>
          </label>
        )}
        <button className="button" disabled={!variant || most === 0}>
          {missing.length > 0 ? `Choose ${missing.map((o) => o.name.toLowerCase()).join(' and ')}` : most === 0 ? 'Sold out' : 'Add to cart'}
        </button>
      </div>
      <p className="added" role="status" key={added}>
        {added > 0 && (
          <>
            It is in your cart. <Link href="/cart">Go to the cart</Link>
          </>
        )}
      </p>
    </form>
  )
}

function Related({ product }: { product: Product }) {
  const { data } = useLoad<ProductList>(`/web-shop/products?kind=${encodeURIComponent(product.kindKey)}&size=6&inStock=true`)
  const others = data?.products.filter((p) => p.slug !== product.slug).slice(0, 5) ?? []
  if (others.length < 2) return null
  return (
    <section className="inner related" aria-label="More like this">
      <h2>More like this</h2>
      <ProductGrid products={others} layout="scroll" />
    </section>
  )
}

export function ProductPage({ slug }: { slug: string }) {
  const { theme } = useShop().front
  const { data: product, error } = useLoad<Product>(`/web-shop/products/${encodeURIComponent(slug)}`)
  const [shown, setShown] = useState(0)
  useTitle(product?.name, product?.description.slice(0, 160))
  if (error instanceof ApiError && error.status === 404) return <NotFound what="product" />
  if (error) return <p className="notice">The product could not be loaded. Check your connection and try again.</p>
  const hint = knownProduct(slug)
  if (!product) {
    return hint ? (
      <div className="inner product-page" data-layout={theme.productPage} aria-busy="true">
        <div className="pictures main-picture">
          <ProductPicture id={hint.imageIds[0]} name={hint.name} kind={hint.kind} isMain />
        </div>
        <div className="facts">
          <p className="eyebrow">{hint.kind}</p>
          <h1>{hint.name}</h1>
          <p className="big-price">
            <PriceRange price={hint.price} priceTo={hint.priceTo} />
          </p>
        </div>
      </div>
    ) : (
      <div className="loading" aria-busy="true" />
    )
  }

  const showsAll = theme.productPage === 'gallery'
  const pictures = showsAll ? product.imageIds : product.imageIds.slice(shown, shown + 1)
  return (
    <>
      <div className="inner product-page" data-layout={theme.productPage}>
        <div className="pictures main-picture">
          {pictures.length === 0 ? <ProductPicture name={product.name} kind={product.kind} isMain /> : pictures.map((id) => <ProductPicture key={id} id={id} name={product.name} isMain />)}
          {!showsAll && product.imageIds.length > 1 && (
            <div className="thumbnails">
              {product.imageIds.map((id, i) => (
                <button key={id} type="button" aria-label={`Picture ${i + 1} of ${product.imageIds.length}`} aria-pressed={i === shown} onClick={() => setShown(i)}>
                  <ProductPicture id={id} name="" />
                </button>
              ))}
            </div>
          )}
        </div>
        <div className="facts">
          <p className="eyebrow">
            <Link href={`/products?kind=${product.kindKey}`}>{product.kind}</Link>
          </p>
          <h1>{product.name}</h1>
          <BuyForm key={product.slug} product={product} />
          {product.description && (
            <div className="prose">
              <RichText text={product.description} />
            </div>
          )}
          {product.facts.length > 0 && (
            <dl>
              {product.facts.map((fact) => (
                <div key={fact.name}>
                  <dt>{fact.name}</dt>
                  <dd>{/^-?\d+(\.\d+)?$/.test(fact.value) && fact.value.length > 4 ? formatNumber(fact.value) : fact.value}</dd>
                </div>
              ))}
            </dl>
          )}
        </div>
      </div>
      <Related product={product} />
    </>
  )
}
