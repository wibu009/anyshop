import { AmountField } from '../components/amount-field'
import { formatQuantity, isDivided, signOf, type Unit, formatPrice } from '../../shared/lib/units'
import { useState } from 'react'
import { NotFound } from './not-found'
import { addToCart } from '../cart'
import { GoesWith } from '../components/goes-with'
import { knownProduct } from '../known-products'
import { ProductPicture } from '../components/picture'
import { PriceRange } from '../components/product-card'
import { RichText } from '../components/rich-text'
import { Link } from '../router'
import { useShop } from '../shop-context'
import type { Product, ProductVariant } from '../types'
import { plain, useTitle } from '../use-title'
import { ApiError } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { describeExtras, missingExtras, priceWith } from '../../shared/lib/extras'
import { formatDate, formatNumber } from '../../shared/lib/format'
import { ExtrasFields } from '../../shared/ui/extras-fields'
import { t } from '../../shared/i18n/t'
import { Reviews } from '../components/reviews'
import { Stars } from '../components/stars'
import { WishButton } from '../components/wish-button'

const few = 3

function Stock({ variant, unit }: { variant: ProductVariant; unit: Unit }) {
  const { theme } = useShop().front
  const left = Number(variant.available)
  if (variant.expectedOn)
    return (
      <p className="stock preorder">
        {t('You can order it now. It should come on {day}.', { day: formatDate(variant.expectedOn) })}
      </p>
    )
  if (left === 0) return <p className="stock none">{t('Sold out')}</p>
  return <p className="stock">{theme.showStock === true && variant.isLimited && left <= few ? t('Only {left} left', { left: formatQuantity(variant.available, unit) }) : t('In stock')}</p>
}

function BuyForm({ product }: { product: Product }) {
  const { variants, options } = product
  const [chosen, setChosen] = useState<Record<string, string>>(() =>
    // What can only be one thing is chosen already.
    Object.fromEntries(options.filter((o) => o.values.length === 1).map((o) => [o.key, o.values[0]!])),
  )
  const [quantity, setQuantity] = useState(1)
  const [added, setAdded] = useState(0)
  const [extras, setExtras] = useState<string[]>([])
  const [note, setNote] = useState('')
  const variant = variants.length === 1 ? variants[0] : variants.find((v) => options.every((o) => (v.options[o.key] ?? '') === (chosen[o.key] ?? '')))
  const missing = options.filter((o) => !chosen[o.key] && variants.some((v) => v.options[o.key]))
  const toChoose = [...missing, ...missingExtras(product.extras, extras)].map((o) => o.name.toLowerCase()).join(', ')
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
        if (!variant || most === 0 || toChoose) return
        addToCart({
          variantId: variant.id,
          slug: product.slug,
          name: product.name,
          options: [...options.map((o) => variant.options[o.key]), describeExtras(product.extras, extras)].filter(Boolean).join(', '),
          imageId: product.imageIds[0] ?? null,
          quantity: Math.min(quantity, most),
          unit: product.unit,
          extras,
          note: note.trim(),
        })
        setAdded((n) => n + 1)
      }}
    >
      <p className="big-price">
        {variant ? (
          <PriceRange price={priceWith(variant.price, product.extras, extras)} priceTo={priceWith(variant.price, product.extras, extras)} regularPrice={variant.regularPrice && priceWith(variant.regularPrice, product.extras, extras)} unit={product.unit} />
        ) : (
          <PriceRange price={prices[0] ?? '0'} priceTo={prices.at(-1) ?? '0'} unit={product.unit} />
        )}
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
      {(product.extras.length > 0 || product.takesNote) && (
        <ExtrasFields groups={product.extras} chosen={extras} onChange={setExtras} note={product.takesNote ? { value: note, onChange: setNote } : undefined} />
      )}
      {/* What is made for the customer is not in stock, it is just there. */}
      {variant && variant.parts.length > 0 && (
        <div className="parts">
          <strong>{t('In the box')}</strong>
          <ul>
            {variant.parts.map((part) => (
              <li key={part.name}>
                {formatQuantity(part.amount)} × {part.name}
              </li>
            ))}
          </ul>
        </div>
      )}
      {variant && variant.steps.length > 0 && (
        <ul className="steps-of-price" aria-label={t('Cheaper from')}>
          {variant.steps.map((step) => (
            <li key={step.from}>
              {t('From {quantity}: {price} each', { quantity: formatQuantity(step.from, product.unit), price: formatPrice(priceWith(step.price, product.extras, extras), product.unit) })}
            </li>
          ))}
        </ul>
      )}
      {variant && (!product.takesNote || variant.isLimited) && <Stock variant={variant} unit={product.unit} />}
      {!variant && missing.length === 0 && <p className="stock none">{t('This combination does not exist. Choose another one.')}</p>}
      <div className="buy-row">
        {(most > 1 || (most > 0 && isDivided(product.unit))) && (
          <label className="amount">
            <span>{isDivided(product.unit) ? t('Quantity in {unit}', { unit: signOf(product.unit) }) : t('Quantity')}</span>
            <AmountField unit={product.unit} value={Math.min(quantity, most)} most={most} onChange={setQuantity} />
          </label>
        )}
        <button className="button" disabled={!variant || most === 0 || toChoose !== ''}>
          {toChoose ? t('Choose {missing}', { missing: toChoose }) : most === 0 ? t('Sold out') : variant?.expectedOn ? t('Order in advance') : t('Add to cart')}
        </button>
      </div>
      <p className="added" role="status" key={added}>
        {added > 0 && (
          <>
            {t('It is in your cart. {link}', { link: <Link href="/cart">{t('Go to the cart')}</Link> })}
          </>
        )}
      </p>
    </form>
  )
}

export function ProductPage({ slug }: { slug: string }) {
  const { theme } = useShop().front
  const { data: product, error } = useLoad<Product>(`/web-shop/products/${encodeURIComponent(slug)}`)
  const [shown, setShown] = useState(0)
  useTitle(product ? product.name : null, product && plain(product.description))
  if (error instanceof ApiError && error.status === 404) return <NotFound what={t('product')} />
  if (error) return <p className="notice">{t('The product could not be loaded. Check your connection and try again.')}</p>
  const hint = knownProduct(slug)
  if (!product) {
    return hint ? (
      <div className="inner product-page" data-layout={theme.productPage} aria-busy="true">
        <div className="pictures main-picture">
          <ProductPicture id={hint.imageIds[0]} name={hint.name} isMain />
        </div>
        <div className="facts">
          <p className="eyebrow">{hint.kind}</p>
          <h1>{hint.name}</h1>
          <p className="big-price">
            <PriceRange price={hint.price} priceTo={hint.priceTo} regularPrice={hint.regularPrice} unit={hint.unit} />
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
          {pictures.length === 0 ? <ProductPicture name={product.name} isMain /> : pictures.map((id) => <ProductPicture key={id} id={id} name={product.name} isMain />)}
          {!showsAll && product.imageIds.length > 1 && (
            <div className="thumbnails">
              {product.imageIds.map((id, i) => (
                <button key={id} type="button" aria-label={t('Picture {i} of {imageIds}', { i: i + 1, imageIds: product.imageIds.length })} aria-pressed={i === shown} onClick={() => setShown(i)}>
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
          {product.rating && (
            <p>
              <a href="#reviews" onClick={(e) => (e.preventDefault(), document.getElementById('reviews')?.scrollIntoView({ behavior: 'smooth' }))}>
                <Stars average={product.rating.average} count={product.rating.count} />
              </a>
            </p>
          )}
          <BuyForm key={product.slug} product={product} />
          <WishButton productId={product.id} name={product.name} hasText />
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
      <div className="inner">
        {product.rating && <Reviews key={product.id} productId={product.id} />}
        <GoesWith variantIds={product.variants.map((v) => v.id)} kind={product.kindKey} hide={[product.slug]} />
      </div>
    </>
  )
}
