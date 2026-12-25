import { useState } from 'react'
import { batchText, type Batch } from '../batches'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { formatQuantity } from '../../../shared/lib/units'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

interface BatchOrder {
  orderId: string
  number: string
  at: string
  quantity: string
}

const toneOf = (daysLeft: number) => (daysLeft < 0 ? 'bad' : daysLeft <= 7 ? 'wait' : 'good')
const leftText = (daysLeft: number) => (daysLeft < 0 ? t('Expired') : daysLeft === 0 ? t('Last day') : t('{count} days left', { count: daysLeft }))

function BatchRow({ batch, onChanged }: { batch: Batch; onChanged: () => Promise<void> }) {
  const user = useUser()
  const [id] = useState(() => crypto.randomUUID())
  const [orders, setOrders] = useState<BatchOrder[]>()
  const { busy, error, run } = useAction()
  const amount = formatQuantity(batch.onHand, batch.unit)
  return (
    <>
      <tr>
        <td>
          {batch.name}
          <div className="muted">{batch.sku}</div>
        </td>
        <td>{batchText(batch)}</td>
        <td>
          {batch.daysLeft !== null && (
            <span className="state" data-tone={toneOf(batch.daysLeft)}>
              {leftText(batch.daysLeft)}
            </span>
          )}
        </td>
        <td>{batch.location}</td>
        <td className="number">{amount}</td>
        <td>
          {can(user, 'ViewOrders') && (
            <button type="button" className="secondary" disabled={busy} aria-label={t('Who got {name}, {batch}', { name: batch.name, batch: batchText(batch) })} onClick={() => void run(async () => setOrders(orders ? undefined : await api.get<BatchOrder[]>(`/stock-batches/${batch.id}/orders`)))}>
              {t('Who got it')}
            </button>
          )}{' '}
          {can(user, 'AdjustStock') && Number(batch.onHand) > 0 && batch.daysLeft !== null && batch.daysLeft < 0 && (
            <button
              type="button"
              disabled={busy}
              aria-label={t('Write off {name}, {batch}', { name: batch.name, batch: batchText(batch) })}
              onClick={() =>
                confirm(t('Write off {amount} of {name}? It leaves the stock.', { amount, name: batch.name })) &&
                void run(async () => {
                  await api.post<void>('/stock-write-offs', { id, locationId: batch.locationId, reason: 'Damaged', note: batchText(batch), lines: [{ variantId: batch.variantId, quantity: batch.onHand, batchId: batch.id }] })
                  await onChanged()
                })
              }
            >
              {t('Write off')}
            </button>
          )}
          <ErrorBox error={error} />
        </td>
      </tr>
      {orders && (
        <tr>
          <td colSpan={6}>
            {orders.length === 0 && <p className="muted">{t('No order got anything of it.')}</p>}
            <ul>
              {orders.map((o) => (
                <li key={o.orderId}>
                  <a href={`#/orders/${o.orderId}`}>{o.number}</a>, {formatTime(o.at)}: {formatQuantity(o.quantity, batch.unit)}
                </li>
              ))}
            </ul>
          </td>
        </tr>
      )}
    </>
  )
}

/** What has expired, and what will soon. */
export function ExpiryPage() {
  const [days, setDays] = useState('30')
  const { data, error, reload } = useLoad<Batch[]>(`/stock-batches${days && `?days=${days}`}`)
  return (
    <>
      <h1>{t('Expiry dates')}</h1>
      <p className="muted">{t('Products with batches are sold in the order in which they expire. Nobody can sell what has expired, so write it off or send it back.')}</p>
      <ErrorBox error={error} />
      <Field label={t('Show')}>
        <select value={days} onChange={(e) => setDays(e.target.value)}>
          <option value="0">{t('What has expired or expires today')}</option>
          <option value="7">{t('What expires within 7 days')}</option>
          <option value="30">{t('What expires within 30 days')}</option>
          <option value="90">{t('What expires within 90 days')}</option>
          <option value="">{t('All batches')}</option>
        </select>
      </Field>
      {data?.length === 0 && <p className="muted">{t('Nothing. Products get batches if their type says so.')}</p>}
      {data && data.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Product')}</th>
                <th>{t('Batch')}</th>
                <th>{t('Status')}</th>
                <th>{t('Location')}</th>
                <th className="number">{t('In stock')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {data.map((batch) => (
                <BatchRow key={batch.id} batch={batch} onChanged={reload} />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
