import { useState } from 'react'
import { batchText, type Batch } from '../batches'
import { can, useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { formatQuantity } from '../../../shared/lib/units'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

interface BatchOrder {
  orderId: string
  number: string
  at: string
  quantity: string
}

const toneOf = (daysLeft: number) => (daysLeft < 0 ? 'bad' : daysLeft <= 7 ? 'wait' : 'good')
const leftText = (daysLeft: number) => (daysLeft < 0 ? t('Expired') : daysLeft === 0 ? t('Last day') : t('{count} days left', { count: daysLeft }))

/** Everybody who has something of it, for example because the maker calls it back. */
function Orders({ batch }: { batch: Batch }) {
  const [orders, setOrders] = useState<BatchOrder[]>([])
  const { data, error } = useLoad<{ total: number; orders: BatchOrder[] }>(`/stock-batches/${batch.id}/orders`)
  const more = useAction()
  if (!data) return <ErrorBox error={error} />
  const all = [...data.orders, ...orders]
  return (
    <>
      {all.length === 0 && <p className="muted">{t('No order got anything of it.')}</p>}
      <ul>
        {all.map((o) => (
          <li key={o.orderId}>
            <a href={`#/orders/${o.orderId}`}>{o.number}</a>, {formatTime(o.at)}: {formatQuantity(o.quantity, batch.unit)}
          </li>
        ))}
      </ul>
      {all.length < data.total && (
        <button type="button" className="secondary" disabled={more.busy} onClick={() => void more.run(async () => setOrders([...orders, ...(await api.get<{ orders: BatchOrder[] }>(`/stock-batches/${batch.id}/orders?skip=${all.length}`)).orders]))}>
          {t('Show more, {count} are missing', { count: data.total - all.length })}
        </button>
      )}
      <ErrorBox error={more.error} />
    </>
  )
}

/** Somebody typed 2062 instead of 2026. */
function Correction({ batch, onDone }: { batch: Batch; onDone: () => void }) {
  const [code, setCode] = useState(batch.code)
  const [expiresOn, setExpiresOn] = useState(batch.expiresOn ?? '')
  const { busy, error, run } = useAction()
  return (
    <form
      className="row"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put<void>(`/stock-batches/${batch.id}`, { code, expiresOn })
          onDone()
        })
      }}
    >
      <Field label={t('Expires on')} error={fieldError(error, 'expiresOn')}>
        <input type="date" value={expiresOn} onChange={(e) => setExpiresOn(e.target.value)} required />
      </Field>
      <Field label={t('Batch number (optional)')} error={fieldError(error, 'code')}>
        <input value={code} maxLength={50} onChange={(e) => setCode(e.target.value)} />
      </Field>
      <button disabled={busy}>{t('Correct it everywhere')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function BatchRow({ batch, onChanged }: { batch: Batch; onChanged: () => Promise<void> }) {
  const user = useUser()
  const [id] = useState(() => crypto.randomUUID())
  const [open, setOpen] = useState<'orders' | 'correction'>()
  const { busy, error, run } = useAction()
  const amount = formatQuantity(batch.onHand, batch.unit)
  const toggle = (what: 'orders' | 'correction') => setOpen(open === what ? undefined : what)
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
            <span className="state" data-tone={batch.onHand === '0' ? undefined : toneOf(batch.daysLeft)}>
              {batch.onHand === '0' ? t('Sold out') : leftText(batch.daysLeft)}
            </span>
          )}
        </td>
        <td>{batch.isOnTheWay ? t('On the way') : batch.location}</td>
        <td className="number">{amount}</td>
        <td>
          {can(user, 'ViewOrders') && (
            <button type="button" className="secondary" aria-expanded={open === 'orders'} aria-label={t('Who got {name}, {batch}', { name: batch.name, batch: batchText(batch) })} onClick={() => toggle('orders')}>
              {t('Who got it')}
            </button>
          )}{' '}
          {can(user, 'AdjustStock') && batch.expiresOn && (
            <button type="button" className="plain" aria-expanded={open === 'correction'} aria-label={t('Correct {name}, {batch}', { name: batch.name, batch: batchText(batch) })} onClick={() => toggle('correction')}>
              {t('Correct')}
            </button>
          )}{' '}
          {can(user, 'AdjustStock') && Number(batch.onHand) > 0 && !batch.isOnTheWay && batch.daysLeft !== null && batch.daysLeft < 0 && (
            <button
              type="button"
              disabled={busy}
              aria-label={t('Write off {name}, {batch}', { name: batch.name, batch: batchText(batch) })}
              onClick={() =>
                confirm(t('Write off {amount} of {name}? It leaves the stock.', { amount, name: batch.name })) &&
                void run(async () => {
                  await api.post<void>('/stock-write-offs', { id, locationId: batch.locationId, reason: 'Damaged', lines: [{ variantId: batch.variantId, quantity: batch.onHand, batchId: batch.id }] })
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
      {open && (
        <tr>
          <td colSpan={6}>
            {open === 'orders' ? <Orders batch={batch} /> : <Correction batch={batch} onDone={() => { setOpen(undefined); void onChanged() }} />}
          </td>
        </tr>
      )}
    </>
  )
}

/** What has expired, what will soon, and where every batch went. */
export function ExpiryPage() {
  const catalog = useCatalog()
  const [days, setDays] = useState('30')
  const [variantId, setVariantId] = useState('')
  const [typed, setTyped] = useState('')
  const [code, setCode] = useState('')
  const query = new URLSearchParams(code ? { code } : days === 'empty' ? { empty: 'true' } : days ? { days } : {})
  if (variantId) query.set('variantId', variantId)
  const { data, error, reload } = useLoad<Batch[]>(`/stock-batches?${query}`)
  return (
    <>
      <h1>{t('Expiry dates')}</h1>
      <p className="muted">{t('Products with batches are sold in the order in which they expire. Nobody can sell what has expired, so write it off or send it back.')}</p>
      <ErrorBox error={error ?? catalog.error} />
      <form
        className="row"
        onSubmit={(e) => {
          e.preventDefault()
          setCode(typed.trim())
        }}
      >
        <Field label={t('Show')}>
          <select value={days} disabled={code !== ''} onChange={(e) => setDays(e.target.value)}>
            <option value="0">{t('What has expired or expires today')}</option>
            <option value="7">{t('What expires within 7 days')}</option>
            <option value="30">{t('What expires within 30 days')}</option>
            <option value="90">{t('What expires within 90 days')}</option>
            <option value="">{t('All batches in stock')}</option>
            <option value="empty">{t('All batches, also what is sold out')}</option>
          </select>
        </Field>
        <Field label={t('Product')}>
          <select value={variantId} onChange={(e) => setVariantId(e.target.value)}>
            <option value="">{t('All products')}</option>
            {catalog.items.filter((v) => v.hasBatches).map((v) => (
              <option key={v.id} value={v.id}>
                {v.name} ({v.sku})
              </option>
            ))}
          </select>
        </Field>
        <Field label={t('Batch number, for example of a recall')}>
          <input
            type="search"
            value={typed}
            maxLength={50}
            onChange={(e) => {
              setTyped(e.target.value)
              if (!e.target.value) setCode('')
            }}
          />
        </Field>
        <button className="secondary">{t('Find')}</button>
      </form>
      {data?.length === 0 && <p className="muted">{code ? t('There is no such batch.') : t('Nothing. Products get batches if their type says so.')}</p>}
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
      {data?.length === 500 && <p className="muted">{t('These are the first 500. Choose a product to see the others.')}</p>}
    </>
  )
}
