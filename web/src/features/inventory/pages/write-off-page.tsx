import { BatchSelect } from '../batches'
import { readQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { LocationSelect } from '../location-select'
import type { Location } from '../types'
import { useCatalog } from '../../catalog/use-catalog'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface WriteOffBody {
  locationId: string
  reason: string
  note: string
  lines: { variantId: string; quantity?: string; serial?: string; batchId?: string }[]
}

export function WriteOffPage() {
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const writeOff = useSafeSubmit<WriteOffBody, unknown>('write-off', '/stock-write-offs')
  const [locationId, setLocationId] = useState('')
  const [variantId, setVariantId] = useState('')
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('Damaged')
  const [note, setNote] = useState('')
  const [saved, setSaved] = useState(false)
  const [batchId, setBatchId] = useState('')
  // The list of batches is read again after every entry.
  const [turn, setTurn] = useState(0)
  const { hasSerials, hasBatches } = catalog.find(variantId) ?? {}
  const done = () => {
    setSaved(true)
    setAmount('')
    setBatchId('')
    setTurn((n) => n + 1)
    setNote('')
  }

  return (
    <>
      <h1>{t('Damaged or lost goods')}</h1>
      <p className="muted">{t('Takes goods out of stock that can no longer be sold. The entry stays in the stock ledger.')}</p>
      <ErrorBox error={catalog.error ?? locations.error} />
      {writeOff.unanswered && (
        <UnansweredNotice what={t('write-off')} onRetry={() => void writeOff.retry(done)} onDiscard={writeOff.discard} />
      )}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          setSaved(false)
          const line = hasSerials ? { variantId, serial: amount } : { variantId, quantity: readQuantity(amount), ...(batchId && { batchId }) }
          void writeOff.submit({ locationId, reason, note, lines: [line] }, done)
        }}
      >
        <LocationSelect locations={locations.data} value={locationId} onChange={(id) => {
          setLocationId(id)
          setBatchId('')
        }} error={fieldError(writeOff.error, 'locationId')} />
        <Field label={t('Product')}>
          <select
            value={variantId}
            onChange={(e) => {
              setVariantId(e.target.value)
              setAmount('')
              setBatchId('')
            }}
            required
          >
            <option value="">{t('Choose…')}</option>
            {catalog.stocked.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name} ({v.sku})
              </option>
            ))}
          </select>
        </Field>
        {hasBatches && locationId && <BatchSelect key={`${variantId} ${locationId} ${turn}`} variantId={variantId} locationId={locationId} value={batchId} onChange={setBatchId} />}
        <Field label={hasSerials ? t('Serial number') : t('Quantity')} error={fieldError(writeOff.error, hasSerials ? 'lines.0.serial' : 'lines.0.quantity')}>
          <input value={amount} onChange={(e) => setAmount(e.target.value)} required inputMode={hasSerials ? 'text' : 'decimal'} />
        </Field>
        <Field label={t('What happened')} error={fieldError(writeOff.error, 'reason')}>
          <select value={reason} onChange={(e) => setReason(e.target.value)}>
            <option value="Damaged">{t('Damaged')}</option>
            <option value="Lost">{t('Lost')}</option>
          </select>
        </Field>
        <Field label={t('Note (optional)')} error={fieldError(writeOff.error, 'note')}>
          <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
        </Field>
        <button disabled={writeOff.busy || writeOff.unanswered}>{t('Take out of stock')}</button>
        <ErrorBox error={writeOff.error} />
      </form>
      {saved && (
        <div className="success" role="status">
          {t('Taken out of stock. {link}', { link: <a href="#/ledger">{t('See the stock ledger')}</a> })}
        </div>
      )}
    </>
  )
}
