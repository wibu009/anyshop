import { useState } from 'react'
import type { CatalogItem } from './use-catalog'
import { can, useUser } from '../account/user-context'
import { useSensitiveAction } from '../account/use-sensitive-action'
import type { CustomerGroup } from '../customers/types'
import type { Location } from '../inventory/types'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney } from '../../shared/lib/format'
import { isDivided, readQuantity, signOf, writeQuantity } from '../../shared/lib/units'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { t } from '../../shared/i18n/t'

interface Saved {
  variantId: string
  locationId: string | null
  groupId: string | null
  from: string
  price: string
}

interface Row {
  id: number
  /** Empty for all variants. */
  variantId: string
  /** "everybody", "group <id>" or "location <id>". */
  who: string
  from: string
  price: string
}

const whoOf = (price: Saved) => (price.locationId ? `location ${price.locationId}` : price.groupId ? `group ${price.groupId}` : 'everybody')

/** The same price for all variants is one row, as somebody typed it. */
function toRows(saved: Saved[], items: CatalogItem[]): Row[] {
  const cases = new Map<string, Saved[]>()
  for (const price of saved) {
    const key = [whoOf(price), price.from, price.price].join(' ')
    cases.set(key, [...(cases.get(key) ?? []), price])
  }
  return [...cases.values()]
    .flatMap((prices) => (items.length > 1 && prices.length === items.length ? [{ ...prices[0]!, variantId: '' }] : prices))
    .map((p, id) => ({ id, variantId: items.length === 1 ? '' : p.variantId, who: whoOf(p), from: p.from === '0' ? '' : writeQuantity(p.from), price: p.price }))
}

function PriceEditor({ productId, items, saved, groups, locations, onSaved }: { productId: string; items: CatalogItem[]; saved: Saved[]; groups: CustomerGroup[]; locations: Location[]; onSaved: () => Promise<void> }) {
  const [rows, setRows] = useState(() => toRows(saved, items))
  const [isSaved, setIsSaved] = useState(false)
  const { busy, error, run, dialog } = useSensitiveAction()
  const unit = items[0]!.unit
  /** The person does not see its name, and leaves its price alone. */
  const isElsewhere = (row: Row) => row.who.startsWith('location') && !locations.some((l) => row.who === `location ${l.id}`)
  const change = (id: number, patch: Partial<Row>) => {
    setIsSaved(false)
    setRows((all) => all.map((row) => (row.id === id ? { ...row, ...patch } : row)))
  }
  // Which row a line of the request came from, to show its mistake there.
  const lines = rows.flatMap((row) => (row.variantId ? [row.variantId] : items.map((i) => i.id)).map((variantId) => ({ row, variantId })))
  const errorOf = (row: Row, field: string) => fieldError(error, `prices.${lines.findIndex((l) => l.row === row)}.${field}`)
  return (
    <form
      className="card wide"
      aria-label={t('Other prices')}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put(`/products/${productId}/prices`, {
            prices: lines.map(({ row, variantId }) => {
              const [kind, id] = row.who.split(' ')
              return { variantId, price: row.price, ...(kind === 'location' ? { locationId: id } : { ...(kind === 'group' && { groupId: id }), ...(row.from.trim() && { from: readQuantity(row.from) }) }) }
            }),
          })
          await onSaved()
          setIsSaved(true)
        })
      }}
    >
      {rows.length === 0 && <p className="muted">{t('Everybody pays the normal price.')}</p>}
      {rows.map((row) => (
        <div className="row" key={row.id}>
          {items.length > 1 && (
            <Field label={t('Variant')}>
              <select value={row.variantId} disabled={isElsewhere(row)} onChange={(e) => change(row.id, { variantId: e.target.value })}>
                <option value="">{t('All variants')}</option>
                {items.map((item) => (
                  <option key={item.id} value={item.id}>
                    {Object.values(item.options).join(', ')}
                  </option>
                ))}
              </select>
            </Field>
          )}
          <Field label={t('For whom')}>
            <select value={row.who} disabled={isElsewhere(row)} onChange={(e) => change(row.id, { who: e.target.value })}>
              <option value="everybody">{t('Everybody who buys more')}</option>
              {groups.map((group) => (
                <option key={group.id} value={`group ${group.id}`}>
                  {group.name}
                </option>
              ))}
              {isElsewhere(row) && <option value={row.who}>{t('At a location where you do not work')}</option>}
              {locations.map((location) => (
                <option key={location.id} value={`location ${location.id}`}>
                  {t('At the counter of {location}', { location: location.name })}
                </option>
              ))}
            </select>
          </Field>
          {!row.who.startsWith('location') && (
            <Field label={isDivided(unit) ? t('From how many {unit}', { unit: signOf(unit) }) : t('From how many')} error={errorOf(row, 'from')}>
              <input className="short" inputMode="decimal" value={row.from} required={row.who === 'everybody'} placeholder={row.who === 'everybody' ? '' : t('any')} onChange={(e) => change(row.id, { from: e.target.value })} />
            </Field>
          )}
          <Field label={t('Price')} error={errorOf(row, 'price')}>
            <MoneyInput value={row.price} onChange={(price) => change(row.id, { price })} required disabled={isElsewhere(row)} />
          </Field>
          <button type="button" className="secondary" disabled={isElsewhere(row)} onClick={() => (setIsSaved(false), setRows((all) => all.filter((r) => r.id !== row.id)))}>
            {t('Remove')}
          </button>
        </div>
      ))}
      <p>
        <button type="button" className="secondary" onClick={() => setRows((all) => [...all, { id: Math.max(0, ...all.map((r) => r.id)) + 1, variantId: '', who: groups[0] ? `group ${groups[0].id}` : 'everybody', from: '', price: '' }])}>
          {t('Add a price')}
        </button>
      </p>
      <button disabled={busy}>{t('Save the prices')}</button> {isSaved && <span role="status">{t('Saved.')}</span>}
      <ErrorBox error={error} />
      {dialog}
    </form>
  )
}

/** Prices for groups of customers, for whoever buys more, and at other locations. */
export function SpecialPrices({ productId, items }: { productId: string; items: CatalogItem[] }) {
  const user = useUser()
  const prices = useLoad<Saved[]>(`/products/${productId}/prices`)
  const groups = useLoad<CustomerGroup[]>('/customer-groups')
  const locations = useLoad<Location[]>('/locations')
  if (!can(user, 'ManageProducts')) return null
  const isReady = prices.data && groups.data && locations.data
  return (
    <>
      <h2>{t('Other prices')}</h2>
      <p className="muted">
        {t('The normal price is {price}. A location can have its own. Of all other prices that fit, the customer pays the lowest one. {link}', {
          price: formatMoney(items[0]!.price), link: <a href="#/customer-groups">{t('Groups of customers')}</a>,
        })}
      </p>
      <ErrorBox error={prices.error ?? groups.error ?? locations.error} />
      {isReady && <PriceEditor key={productId} productId={productId} items={items} saved={prices.data!} groups={groups.data!} locations={locations.data!} onSaved={prices.reload} />}
    </>
  )
}
