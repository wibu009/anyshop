import { formatQuantity, isDivided, readQuantity, signOf } from '../../../shared/lib/units'
import { useState } from 'react'
import { LocationSelect } from '../location-select'
import type { Location, Supplier } from '../types'
import { DrawerSelect, useDrawers } from '../../accounting/drawers'
import { can, useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface ReceiveBody {
  locationId: string
  supplierId: string | null
  supplierReference: string | null
  paidFrom?: string
  cashShiftId?: string
  lines: { variantId: string; quantity?: string; serials?: string[]; unitCost?: string; totalCost?: string; price?: string; batch?: string; expiresOn?: string }[]
}

interface Row {
  id: number
  variantId: string
  quantity: string
  serials: string
  unitCost: string
  price: string
  batch: string
  expiresOn: string
}

const emptyRow = (id: number): Row => ({ id, variantId: '', quantity: '', serials: '', unitCost: '', price: '', batch: '', expiresOn: '' })

const waysToPay: Record<string, string> = { Later: t('Later: the shop owes it'), Bank: t('Paid from the bank account'), Drawer: t('Paid in cash from a drawer'), Owner: t('The owner paid it privately') }

function CashDrawer(props: { value: string; onChange: (id: string) => void; error?: string }) {
  return <DrawerSelect drawers={useDrawers()} {...props} />
}

export function ReceivePage() {
  const user = useUser()
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const suppliers = useLoad<Supplier[]>('/suppliers')
  const receipt = useSafeSubmit<ReceiveBody, unknown>('goods receipt', '/goods-receipts')
  const [locationId, setLocationId] = useState('')
  const [supplierId, setSupplierId] = useState('')
  const [reference, setReference] = useState('')
  const [paidFrom, setPaidFrom] = useState('')
  const [drawer, setDrawer] = useState('')
  const [rows, setRows] = useState([emptyRow(0)])
  const [saved, setSaved] = useState(false)
  // How many receipts this page saved. Every one can change what a drawer holds.
  const [turn, setTurn] = useState(0)
  const [arrived, setArrived] = useState('')

  const change = (id: number, patch: Partial<Row>) =>
    setRows((all) => all.map((row) => (row.id === id ? { ...row, ...patch } : row)))
  const done = () => {
    setSaved(true)
    setTurn((n) => n + 1)
    setArrived(rows.map((row) => `${row.variantId}~${catalog.find(row.variantId)?.hasSerials ? splitValues(row.serials).length : Math.min(9999, Math.ceil(Number(readQuantity(row.quantity)) || 0))}`).join(','))
    setReference('')
    // The products stay chosen, because the next delivery is often the same.
    setRows((all) => all.map((row) => ({ ...emptyRow(row.id), variantId: row.variantId })))
  }
  const submit = () => {
    setSaved(false)
    const lines = rows.map((row) =>
      catalog.find(row.variantId)?.hasSerials
        ? {
            variantId: row.variantId,
            serials: splitValues(row.serials),
            unitCost: row.unitCost,
            ...(row.price && { price: row.price }),
          }
        : { variantId: row.variantId, quantity: readQuantity(row.quantity), ...(catalog.find(row.variantId)?.hasBatches && { batch: row.batch, expiresOn: row.expiresOn }), ...(catalog.find(row.variantId)?.isIngredient ? { totalCost: row.unitCost } : { unitCost: row.unitCost }) },
    )
    void receipt.submit({ locationId, supplierId: supplierId || null, supplierReference: reference || null, ...(paidFrom && { paidFrom }), ...(paidFrom === 'Drawer' && { cashShiftId: drawer }), lines }, done)
  }

  return (
    <>
      <h1>{t('Receive goods')}</h1>
      <ErrorBox error={catalog.error ?? locations.error ?? suppliers.error} />
      {receipt.unanswered && (
        <UnansweredNotice what={t('goods receipt')} onRetry={() => void receipt.retry(done)} onDiscard={receipt.discard} />
      )}
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
      >
        <LocationSelect
          locations={locations.data}
          value={locationId}
          onChange={setLocationId}
          error={fieldError(receipt.error, 'locationId')}
        />
        <div className="row">
          <Field label={paidFrom ? t('Supplier') : t('Supplier (optional)')} error={fieldError(receipt.error, 'supplierId')}>
            <select value={supplierId} onChange={(e) => setSupplierId(e.target.value)} required={paidFrom !== ''}>
              <option value="">{t('None')}</option>
              {suppliers.data
                ?.filter((s) => !s.isArchived)
                .map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                  </option>
                ))}
            </select>
          </Field>
          <Field label={t('Number on their document (optional)')} error={fieldError(receipt.error, 'supplierReference')}>
            <input value={reference} onChange={(e) => setReference(e.target.value)} maxLength={100} />
          </Field>
        </div>
        <div className="row">
          <Field label={t('How it is paid')} error={fieldError(receipt.error, 'paidFrom')}>
            <select value={paidFrom} onChange={(e) => setPaidFrom(e.target.value)}>
              <option value="">{t('Do not write it down')}</option>
              {Object.entries(waysToPay)
                .filter(([way]) => way === 'Later' || can(user, 'PaySuppliers', 'KeepBooks'))
                .map(([way, name]) => (
                  <option key={way} value={way}>
                    {name}
                  </option>
                ))}
            </select>
          </Field>
          {paidFrom === 'Drawer' && <CashDrawer key={turn} value={drawer} onChange={setDrawer} error={fieldError(receipt.error, 'cashShiftId')} />}
        </div>
        {rows.map((row, index) => {
          const item = catalog.find(row.variantId)
          return (
            <div className="row" key={row.id}>
              <Field label={t('Product')}>
                <select value={row.variantId} onChange={(e) => change(row.id, { variantId: e.target.value })} required>
                  <option value="">{t('Choose…')}</option>
                  {catalog.stocked
                    .filter((v) => !v.isArchived)
                    .map((v) => (
                      <option key={v.id} value={v.id}>
                        {v.name} ({v.sku})
                      </option>
                    ))}
                </select>
              </Field>
              {item?.hasSerials ? (
                <Field label={t('Serial numbers, one per line')} error={fieldError(receipt.error, `lines.${index}.serials`)}>
                  <textarea value={row.serials} rows={4} onChange={(e) => change(row.id, { serials: e.target.value })} required />
                  <small className="muted">{t('{length} pieces', { length: splitValues(row.serials).length })}</small>
                </Field>
              ) : (
                <Field label={t('Quantity')} error={fieldError(receipt.error, `lines.${index}.quantity`)}>
                  <input
                    value={row.quantity}
                    onChange={(e) => change(row.id, { quantity: e.target.value })}
                    required
                    inputMode="decimal"
                    placeholder={isDivided(item?.unit) ? formatQuantity('0', item?.unit) : undefined}
                  />
                </Field>
              )}
              {item?.hasBatches && (
                <>
                  <Field label={t('Expires on')} error={fieldError(receipt.error, `lines.${index}.expiresOn`)}>
                    <input type="date" value={row.expiresOn} onChange={(e) => change(row.id, { expiresOn: e.target.value })} required />
                  </Field>
                  <Field label={t('Batch number (optional)')} error={fieldError(receipt.error, `lines.${index}.batch`)}>
                    <input value={row.batch} maxLength={50} onChange={(e) => change(row.id, { batch: e.target.value })} />
                  </Field>
                </>
              )}
              {/* Nobody knows what a gram of sugar costs, but everybody knows what the bag did. */}
              <Field label={item?.isIngredient ? t('Cost of all of it') : isDivided(item?.unit) ? t('Cost per {unit}', { unit: signOf(item?.unit) }) : t('Cost per piece')} error={fieldError(receipt.error, `lines.${index}.${item?.isIngredient ? 'totalCost' : 'unitCost'}`)}>
                <MoneyInput value={row.unitCost} onChange={(unitCost) => change(row.id, { unitCost })} required />
              </Field>
              {item?.hasSerials && can(user, 'ManageProducts') && (
                <Field label={t('Own selling price (optional)')} error={fieldError(receipt.error, `lines.${index}.price`)}>
                  <MoneyInput value={row.price} onChange={(price) => change(row.id, { price })} />
                </Field>
              )}
              {rows.length > 1 && (
                <button type="button" className="secondary" onClick={() => setRows((all) => all.filter((r) => r.id !== row.id))}>
                  {t('Remove')}
                </button>
              )}
            </div>
          )
        })}
        <p>
          <button
            type="button"
            className="secondary"
            onClick={() => setRows((all) => [...all, emptyRow(Math.max(...all.map((r) => r.id)) + 1)])}
          >
            {t('Add another product')}
          </button>
        </p>
        <button disabled={receipt.busy || receipt.unanswered}>{t('Receive')}</button>
        <ErrorBox error={receipt.error} />
      </form>
      {saved && (
        <div className="success" role="status">
          {t('Goods received. {link}', { link: <a href="#/stock">{t('See stock')}</a> })}{' '}
          <a href={`#/labels/${arrived}`}>{t('Print labels')}</a>
        </div>
      )}
    </>
  )
}
