import { BatchSelect } from '../batches'
import { readQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { LocationSelect } from '../location-select'
import type { Location, Supplier } from '../types'
import { useCatalog } from '../../catalog/use-catalog'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface Row {
  id: number
  variantId: string
  /** A quantity, or a serial number. */
  what: string
  batchId: string
}

/** Goods that go back to a supplier leave the stock, and the shop owes less. */
export function SendBackPage() {
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const suppliers = useLoad<Supplier[]>('/suppliers')
  const parcel = useSafeSubmit<object, void>('goods to supplier', '/supplier-returns')
  const [locationId, setLocationId] = useState('')
  const [supplierId, setSupplierId] = useState('')
  const [credit, setCredit] = useState('')
  const [note, setNote] = useState('')
  const [rows, setRows] = useState<Row[]>([{ id: 0, variantId: '', what: '', batchId: '' }])
  const [saved, setSaved] = useState(false)
  const change = (id: number, patch: Partial<Row>) => setRows((all) => all.map((row) => (row.id === id ? { ...row, ...patch } : row)))
  const done = () => {
    setSaved(true)
    setCredit('')
    setNote('')
    setRows([{ id: 0, variantId: '', what: '', batchId: '' }])
  }
  const { error } = parcel
  return (
    <>
      <h1>{t('Send goods back')}</h1>
      <p className="muted">{t('Goods that a supplier takes back leave the stock, and the shop owes the supplier less. Write off broken goods that nobody takes back on the page “Damaged or lost”.')}</p>
      <ErrorBox error={catalog.error ?? locations.error ?? suppliers.error} />
      {parcel.unanswered && <UnansweredNotice what={t('goods to a supplier')} onRetry={() => void parcel.retry(done)} onDiscard={parcel.discard} />}
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          setSaved(false)
          const lines = rows.map((r) => ({ variantId: r.variantId, ...(catalog.find(r.variantId)?.hasSerials ? { serial: r.what } : { quantity: readQuantity(r.what), ...(r.batchId && { batchId: r.batchId }) }) }))
          void parcel.submit({ supplierId, locationId, lines, ...(credit && { credit }), ...(note.trim() && { note }) }, done)
        }}
      >
        <LocationSelect locations={locations.data} value={locationId} onChange={(id) => {
          setLocationId(id)
          // A batch belongs to one location.
          setRows((all) => all.map((row) => ({ ...row, batchId: '' })))
        }} error={fieldError(error, 'locationId')} />
        <Field label={t('Supplier')} error={fieldError(error, 'supplierId')}>
          <select value={supplierId} onChange={(e) => setSupplierId(e.target.value)} required>
            <option value="">{t('Choose…')}</option>
            {suppliers.data?.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </select>
        </Field>
        {rows.map((row, index) => {
          const hasSerials = catalog.find(row.variantId)?.hasSerials
          return (
            <div className="row" key={row.id}>
              <Field label={t('Product')}>
                <select value={row.variantId} onChange={(e) => change(row.id, { variantId: e.target.value, what: '', batchId: '' })} required>
                  <option value="">{t('Choose…')}</option>
                  {catalog.stocked.map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.name} ({v.sku})
                    </option>
                  ))}
                </select>
              </Field>
              {catalog.find(row.variantId)?.hasBatches && locationId && <BatchSelect key={`${row.variantId} ${locationId}`} variantId={row.variantId} locationId={locationId} value={row.batchId} onChange={(batchId) => change(row.id, { batchId })} />}
              <Field label={hasSerials ? t('Serial number') : t('Quantity')} error={fieldError(error, `lines.${index}.${hasSerials ? 'serial' : 'quantity'}`)}>
                <input value={row.what} onChange={(e) => change(row.id, { what: e.target.value })} required inputMode={hasSerials ? 'text' : 'decimal'} />
              </Field>
              {rows.length > 1 && (
                <button type="button" className="secondary" onClick={() => setRows((all) => all.filter((r) => r.id !== row.id))}>
                  {t('Remove')}
                </button>
              )}
            </div>
          )
        })}
        <p>
          <button type="button" className="secondary" onClick={() => setRows((all) => [...all, { id: Math.max(...all.map((r) => r.id)) + 1, variantId: '', what: '', batchId: '' }])}>
            {t('Add another product')}
          </button>
        </p>
        <Field label={t('What the supplier gives for all of it (optional, otherwise what it cost)')} error={fieldError(error, 'credit')}>
          <MoneyInput value={credit} onChange={setCredit} />
        </Field>
        <Field label={t('Note (optional)')} error={fieldError(error, 'note')}>
          <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
        </Field>
        <button disabled={parcel.busy || parcel.unanswered}>{t('Send it back')}</button>
        <ErrorBox error={error} />
      </form>
      {saved && (
        <div className="success" role="status">
          {t('The goods are out of stock. {link}', { link: <a href="#/ledger">{t('See the stock ledger')}</a> })}
        </div>
      )}
    </>
  )
}
