import { formatQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { can, useUser } from '../../account/user-context'
import { CategorySelect, isIn, useCategories } from '../../catalog/category-select'
import type { Product, Variant } from '../../catalog/types'
import { useCatalog } from '../../catalog/use-catalog'
import { inTransitId, type Location, type StockLevel } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

function PriceCell({ variant, name, onSaved }: { variant: Variant; name: string; onSaved: () => Promise<void> }) {
  const [price, setPrice] = useState<string>()
  const { busy, error, run } = useAction()
  if (price === undefined) {
    return (
      <>
        {formatMoney(variant.price)}{' '}
        <button
          type="button"
          className="secondary"
          aria-label={t('Change price of {name}', { name })}
          onClick={() => setPrice(variant.price)}
        >
          {t('Change')}
        </button>
      </>
    )
  }
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put(`/variants/${variant.id}/price`, { price })
          await onSaved()
          setPrice(undefined)
        })
      }}
    >
      <MoneyInput aria-label={t('New price of {name}', { name })} value={price} onChange={setPrice} required />{' '}
      <button disabled={busy}>{t('Save price')}</button>{' '}
      <button type="button" className="secondary" onClick={() => setPrice(undefined)}>
        {t('Cancel')}
      </button>
      <ErrorBox error={error} />
    </form>
  )
}

export function StockPage() {
  const user = useUser()
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const categories = useCategories().data ?? []
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const words = text.toLowerCase().split(/\s+/).filter(Boolean)
  const items = catalog.items.filter((i) => isIn(categories, i.product.categoryId, categoryId) && words.every((word) => `${i.name} ${i.sku} ${i.barcode ?? ''}`.toLowerCase().includes(word)))

  const has = (id: string) => levels.data?.some((l) => l.locationId === id && l.onHand !== '0')
  const places = [
    ...(locations.data?.filter((l) => !l.isClosed || has(l.id)) ?? []),
    ...(has(inTransitId) ? [{ id: inTransitId, name: t('On the way#goods') }] : []),
  ]

  const describe = (product: Product) =>
    catalog.types
      ?.find((t) => t.id === product.productTypeId)
      ?.attributes.filter((a) => product.attributes[a.key] !== undefined)
      .map((a) => {
        const value = product.attributes[a.key]
        return `${a.name}: ${value === true ? t('Yes') : value === false ? t('No') : value}`
      })
      .join(', ')

  return (
    <>
      <h1>{t('Stock')}</h1>
      <ErrorBox error={catalog.error ?? locations.error ?? levels.error} />
      {catalog.products?.length === 0 && !can(user, 'PrepareConfiguration') && <p>{t('There are no products yet.')}</p>}
      {catalog.products?.length === 0 && can(user, 'PrepareConfiguration') && (
        <p>
          {t('There are no products yet. Set the shop up with a {link}, or start with a {link2} of your own.', { link: <a href="#/quick-start">{t('quick start')}</a>, link2: <a href="#/product-types">{t('product type')}</a> })}
        </p>
      )}
      {catalog.items.length > 0 && (
        <div className="row">
          <Field label={t('Find a product')}>
            <input type="search" value={text} onChange={(e) => setText(e.target.value)} />
          </Field>
          <CategorySelect value={categoryId} onChange={setCategoryId} none={t('All categories')} />
        </div>
      )}
      {catalog.items.length > 0 && items.length === 0 && <p>{t('No product fits.')}</p>}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Product')}</th>
              <th>{t('SKU')}</th>
              <th className="number">{t('Price ({shopCurrency})', { shopCurrency: shopCurrency() })}</th>
              <th className="number">{t('Average cost')}</th>
              {places.map((l) => (
                <th key={l.id} className="number">
                  {l.name}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {items.map((item) => (
              <tr key={item.id}>
                <td>
                  <a href={`#/products/${item.product.id}`}>{item.name}</a>
                  <div className="muted">
                    {describe(item.product)}
                    {item.isArchived && ' ' + t('Archived.')}
                  </div>
                </td>
                <td>{item.sku}</td>
                <td className="number">
                  {can(user, 'ManageProducts') ? (
                    <PriceCell variant={item} name={item.name} onSaved={catalog.reload} />
                  ) : (
                    formatMoney(item.price)
                  )}
                </td>
                <td className="number">{item.hasSerials ? t('Per piece') : item.averageCost ? formatMoney(item.averageCost) : '—'}</td>
                {places.map((l) => {
                  const level = levels.data?.find((x) => x.variantId === item.id && x.locationId === l.id)
                  return (
                    <td key={l.id} className="number">
                      {item.hasStock ? formatQuantity(level?.onHand ?? '0', item.unit) : <span className="muted">{item.isBundle ? t('Bundle') : t('Made to order')}</span>}
                      {level && level.reserved !== '0' && <div className="muted">{t('{reserved} reserved', { reserved: formatQuantity(level.reserved, item.unit) })}</div>}
                      {level && level.expired !== '0' && <div className="muted">{t('{expired} expired', { expired: formatQuantity(level.expired, item.unit) })}</div>}
                    </td>
                  )
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
