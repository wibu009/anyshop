import { useState } from 'react'
import { OptionFields } from '../option-fields'
import { Recipes } from '../recipe-form'
import { ShopWindowForm } from '../shop-window-form'
import { SpecialPrices } from '../special-prices'
import type { Variant } from '../types'
import { useCatalog, type CatalogItem } from '../use-catalog'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { PieceList } from '../../inventory/piece-list'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { formatMoney, shopCurrency } from '../../../shared/lib/format'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

function VariantRow({ item, onSaved }: { item: CatalogItem; onSaved: () => Promise<void> }) {
  const [editing, setEditing] = useState(false)
  const [price, setPrice] = useState('')
  const [barcode, setBarcode] = useState('')
  const canEdit = can(useUser(), 'ManageProducts')
  // While the shop is stopped, the owner proves that it is them, and can still put a price right.
  const { busy, error, run, dialog } = useSensitiveAction()
  // What the fields showed at first. Only a field that a person changed is sent, so an old page never undoes the
  // work of someone else.
  const [shown, setShown] = useState({ price: '', barcode: '', weight: '' })
  const [weight, setWeight] = useState('')
  const edit = () => {
    const now = { price: item.price, barcode: item.barcode ?? '', weight: item.weight?.toString() ?? '' }
    setShown(now)
    setWeight(now.weight)
    setPrice(now.price)
    setBarcode(now.barcode)
    setEditing(true)
  }
  const save = () =>
    run(async () => {
      try {
        if (barcode !== shown.barcode) {
          await api.put<Variant>(`/variants/${item.id}/barcode`, { barcode })
          setShown((all) => ({ ...all, barcode }))
        }
        if (weight !== shown.weight) {
          await api.put<Variant>(`/variants/${item.id}/weight`, { weight: weight.trim() === '' ? null : Number(weight) })
          setShown((all) => ({ ...all, weight }))
        }
        if (price !== shown.price) await api.put<Variant>(`/variants/${item.id}/price`, { price })
        setEditing(false)
      } finally {
        await onSaved()
      }
    })

  return (
    <tr>
      <td>
        {Object.values(item.options).join(', ') || '—'}
        {item.isArchived && <div className="muted">{t('Archived: sold out, not bought in')}</div>}
        <ErrorBox error={error} />
        {dialog}
      </td>
      <td>{item.sku}</td>
      <td>
        {editing ? (
          <input aria-label={t('Barcode of {sku}', { sku: item.sku })} value={barcode} onChange={(e) => setBarcode(e.target.value)} maxLength={64} />
        ) : (
          (item.barcode ?? '—')
        )}
      </td>
      <td className="number">
        {editing ? (
          <input className="short" aria-label={t('Weight of {sku} in grams', { sku: item.sku })} inputMode="numeric" pattern="[0-9]*" value={weight} onChange={(e) => setWeight(e.target.value.replace(/\D/g, ''))} maxLength={7} />
        ) : (
          (item.weight ?? '—')
        )}
      </td>
      <td className="number">
        {editing ? <MoneyInput aria-label={t('Price of {sku}', { sku: item.sku })} value={price} onChange={setPrice} /> : formatMoney(item.price)}
      </td>
      <td>
        {!canEdit ? null : editing ? (
          <>
            <button type="button" disabled={busy} onClick={() => void save()}>
              {t('Save')}
            </button>{' '}
            <button type="button" className="secondary" onClick={() => setEditing(false)}>
              {t('Cancel')}
            </button>
          </>
        ) : (
          <>
            <button type="button" className="secondary" aria-label={t('Edit {sku}', { sku: item.sku })} onClick={edit}>
              {t('Edit')}
            </button>{' '}
            <button
              type="button"
              className="secondary"
              aria-label={`${item.isArchived ? t('Bring back') : t('Archive')} ${item.sku}`}
              disabled={busy}
              onClick={() =>
                void run(async () => {
                  await api.post(`/variants/${item.id}/${item.isArchived ? 'restore' : 'archive'}`)
                  await onSaved()
                })
              }
            >
              {item.isArchived ? t('Bring back') : t('Archive')}
            </button>
          </>
        )}
      </td>
    </tr>
  )
}

export function ProductPage({ id }: { id: string }) {
  const user = useUser()
  const catalog = useCatalog()
  const { busy, error, run } = useAction()
  const [options, setOptions] = useState<Record<string, string>>({})
  const [price, setPrice] = useState('')
  const items = catalog.items.filter((item) => item.product.id === id)
  const product = items[0]?.product
  const type = catalog.types?.find((t) => t.id === product?.productTypeId)
  if (!product || !type) return catalog.products ? <p>{t('This product does not exist.')}</p> : <ErrorBox error={catalog.error} />

  const offered = type.options.filter((o) => !o.isArchived)
  const addVariants = () =>
    run(async () => {
      const chosen = Object.entries(options).map(([key, text]) => [key, splitValues(text)] as const)
      await api.post(`/products/${id}/variants`, {
        options: Object.fromEntries(chosen.filter(([, list]) => list.length > 0)),
        price,
      })
      setOptions({})
      await catalog.reload()
    })

  return (
    <>
      <h1>{product.name}</h1>
      <dl>
        <dt>{t('Type')}</dt>
        <dd>{type.name}</dd>
        {type.attributes
          .filter((a) => product.attributes[a.key] !== undefined)
          .map((a) => {
            const value = product.attributes[a.key]
            return (
              <div key={a.key} style={{ display: 'contents' }}>
                <dt>{a.name}</dt>
                <dd>{value === true ? t('Yes') : value === false ? t('No') : value}</dd>
              </div>
            )
          })}
      </dl>
      {can(user, 'ManageProducts') && (
        <>
          {type.isIngredient ? <p className="muted">{t('This is an ingredient, so nobody sells it.')}</p> : <h2>{t('In the web shop')}</h2>}
          <ShopWindowForm key={product.id} product={product} isIngredient={type.isIngredient} canWait={!type.isIngredient && ['Quantity', 'Batch'].includes(type.trackingMode)} onSaved={catalog.reload} />
        </>
      )}

      <h2>{t('Variants')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{type.options.map((o) => o.name).join(', ') || t('Variant')}</th>
              <th>{t('SKU')}</th>
              <th>{t('Barcode')}</th>
              <th className="number">{t('Weight (g)')}</th>
              <th className="number">{t('Price ({shopCurrency})', { shopCurrency: shopCurrency() })}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {items.map((item) => (
              <VariantRow key={item.id} item={item} onSaved={catalog.reload} />
            ))}
          </tbody>
        </table>
      </div>

      {!type.isIngredient && <SpecialPrices key={items.length} productId={id} items={items} />}

      {can(user, 'ManageProducts') && offered.length > 0 && !type.isArchived && (
        <form
          className="card"
          onSubmit={(e) => {
            e.preventDefault()
            void addVariants()
          }}
        >
          <h3>{t('Add variants')}</h3>
          <OptionFields options={offered} values={options} onChange={setOptions} errorOf={(key) => fieldError(error, `options.${key}`)} />
          <Field label={t('Price of the new variants')} error={fieldError(error, 'price')}>
            <MoneyInput value={price} onChange={setPrice} required />
          </Field>
          <button disabled={busy}>{t('Add variants')}</button>
          <ErrorBox error={error} />
        </form>
      )}

      {(type.trackingMode === 'None' || type.trackingMode === 'Bundle') && can(user, 'ManageProducts') && <Recipes type={type} items={items} all={catalog.items} />}
      {type.trackingMode === 'Serial' && can(user, 'ManageProducts') && items.map((item) => <PieceList key={item.id} item={item} />)}
    </>
  )
}
