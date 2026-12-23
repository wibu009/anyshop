import { useState } from 'react'
import type { Product, ProductType, Variant } from '../../catalog/types'
import type { Location, StockLevel } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'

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
      <input
        aria-label={`New price of ${name}`}
        value={price}
        onChange={(e) => setPrice(e.target.value)}
        inputMode="decimal"
        required
      />{' '}
      <button disabled={busy}>Save price</button>{' '}
      <button type="button" className="secondary" onClick={() => setPrice(undefined)}>
        Cancel
      </button>
      <ErrorBox error={error} />
    </form>
  )
}

export function StockPage() {
  const products = useLoad<Product[]>('/products')
  const types = useLoad<ProductType[]>('/product-types')
  const locations = useLoad<Location[]>('/locations')
  const levels = useLoad<StockLevel[]>('/stock-levels')

  const describe = (product: Product) =>
    types.data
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
      <ErrorBox error={products.error ?? types.error ?? locations.error ?? levels.error} />
      {products.data?.length === 0 && (
        <p>
          There are no products yet. Start with a <a href="#/product-types">product type</a>.
        </p>
      )}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Product</th>
              <th>SKU</th>
              <th className="number">Price</th>
              <th className="number">Average cost</th>
              {locations.data?.map((l) => (
                <th key={l.id} className="number">
                  {l.name}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {products.data?.flatMap((product) =>
              product.variants.map((variant) => (
                <tr key={variant.id}>
                  <td>
                    {product.name}
                    <div className="muted">{describe(product)}</div>
                  </td>
                  <td>{variant.sku}</td>
                  <td className="number">
                    <PriceCell variant={variant} name={product.name} onSaved={products.reload} />
                  </td>
                  <td className="number">{formatMoney(variant.averageCost)}</td>
                  {locations.data?.map((l) => (
                    <td key={l.id} className="number">
                      {formatNumber(
                        levels.data?.find((x) => x.variantId === variant.id && x.locationId === l.id)?.onHand ?? '0',
                      )}
                    </td>
                  ))}
                </tr>
              )),
            )}
          </tbody>
        </table>
      </div>
    </>
  )
}
