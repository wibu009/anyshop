import { useLoad } from '../../shared/hooks/use-load'
import { formatDate } from '../../shared/lib/format'
import { formatQuantity, type Unit } from '../../shared/lib/units'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export interface Batch {
  id: string
  variantId: string
  name: string
  sku: string
  locationId: string
  location: string
  /** Empty if the box has none. */
  code: string
  /** null if nobody knows it, because the goods left before they arrived. */
  expiresOn: string | null
  daysLeft: number | null
  onHand: string
  unit: Unit
  isOnTheWay: boolean
}

export const batchText = (batch: Batch) =>
  [batch.code, batch.expiresOn ? (batch.daysLeft! < 0 ? t('expired on {day}', { day: formatDate(batch.expiresOn) }) : t('good until {day}', { day: formatDate(batch.expiresOn) })) : t('unknown')].filter(Boolean).join(', ')

/** Which box somebody took the goods from. */
export function BatchSelect({ variantId, locationId, value, onChange }: { variantId: string; locationId: string; value: string; onChange: (id: string) => void }) {
  const { data, error } = useLoad<Batch[]>(`/stock-batches?variantId=${variantId}`)
  return (
    <Field label={t('Batch')} error={error instanceof Error ? error.message : undefined}>
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">{t('What expires first')}</option>
        {data
          ?.filter((b) => b.locationId === locationId && Number(b.onHand) > 0)
          .map((b) => (
            <option key={b.id} value={b.id}>
              {batchText(b)}: {formatQuantity(b.onHand, b.unit)}
            </option>
          ))}
      </select>
    </Field>
  )
}
