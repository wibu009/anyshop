import { useState } from 'react'
import { can, useUser } from '../../account/user-context'
import type { Product, Variant } from '../../catalog/types'
import { useCatalog } from '../../catalog/use-catalog'
import type { Location, StockLevel } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { MoneyInput } from '../../../shared/ui/money-input'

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
          aria-label={`Change price of ${name}`}
          onClick={() => setPrice(variant.price)}
        >
          Change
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
      <MoneyInput aria-label={`New price of ${name}`} value={price} onChange={setPrice} required />{' '}
      <button disabled={busy}>Save price</button>{' '}
      <button type="button" className="secondary" onClick={() => setPrice(undefined)}>
        Cancel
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

  const describe = (product: Product) =>
    catalog.types
      ?.find((t) => t.id === product.productTypeId)
      ?.attributes.filter((a) => product.attributes[a.key] !== undefined)
      .map((a) => {
        const value = product.attributes[a.key]
        return `${a.name}: ${value === true ? 'Yes' : value === false ? 'No' : value}`
      })
      .join(', ')

  return (
    <>
      <h1>Stock</h1>
      <ErrorBox error={catalog.error ?? locations.error ?? levels.error} />
      {catalog.products?.length === 0 && !can(user, 'PrepareConfiguration') && <p>There are no products yet.</p>}
      {catalog.products?.length === 0 && can(user, 'PrepareConfiguration') && (
        <p>
          There are no products yet. Set the shop up with a <a href="#/quick-start">quick start</a>, or start with a{' '}
          <a href="#/product-types">product type</a> of your own.
        </p>
      )}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Product</th>
              <th>SKU</th>
              <th className="number">Price ({shopCurrency()})</th>
              <th className="number">Average cost</th>
              {locations.data?.map((l) => (
                <th key={l.id} className="number">
                  {l.name}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {catalog.items.map((item) => (
              <tr key={item.id}>
                <td>
                  <a href={`#/products/${item.product.id}`}>{item.name}</a>
                  <div className="muted">
                    {describe(item.product)}
                    {item.isArchived && ' Archived.'}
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
                <td className="number">{item.hasSerials ? 'Per piece' : item.averageCost ? formatMoney(item.averageCost) : '—'}</td>
                {locations.data?.map((l) => {
                  const level = levels.data?.find((x) => x.variantId === item.id && x.locationId === l.id)
                  return (
                    <td key={l.id} className="number">
                      {formatNumber(level?.onHand ?? '0')}
                      {level && level.reserved !== '0' && <div className="muted">{formatNumber(level.reserved)} reserved</div>}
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
