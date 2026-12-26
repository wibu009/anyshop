import { useState } from 'react'
import { rememberLink } from '../links'
import { statusNames, tones, type RepairSummary, type SoldThing } from '../types'
import { can, useUser } from '../../account/user-context'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { keepEnter } from '../../orders/scanner'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatDate, formatMoney, formatTime, shopCurrency, takesRepairs } from '../../../shared/lib/format'
import { newToken } from '../../../shared/lib/token'
import { formatQuantity } from '../../../shared/lib/units'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface IntakeBody {
  locationId: string
  customerName: string
  phone: string
  orderLineId?: string
  item?: string
  serial?: string
  isUnderWarranty: boolean
  fault: string
  accessories?: string
  estimate?: string
  promisedOn?: string
  trackingToken: string
}

/** Whether the shop repairs something for free, for whoever stands at the counter. */
function SoldList({ found, onTake }: { found: SoldThing[]; onTake?: (thing: SoldThing) => void }) {
  if (found.length === 0) return <p>{t('Nobody bought this here. It needs the whole serial number, the number of an order, or the whole phone number.')}</p>
  return (
    <ul className="sold-things" aria-label={t('What the customer bought')}>
      {found.map((thing) => (
        <li key={thing.orderLineId}>
          <div>
            <strong>{thing.productName}</strong>
            {thing.options && <span className="muted"> {thing.options}</span>}
            {thing.serial && <div className="muted">S/N {thing.serial}</div>}
            <div className="muted">
              {t('{quantity}, sold {day} with order {number}', { quantity: formatQuantity(thing.quantity, thing.unit), day: formatTime(thing.soldAt), number: <a href={`#/orders/${thing.orderId}`}>{thing.orderNumber}</a> })}
            </div>
          </div>
          <span className="state" data-tone={thing.isUnderWarranty && !thing.hasComeBack ? 'good' : 'bad'}>
            {thing.hasComeBack ? t('Came back to the shop') : thing.until === null ? t('No warranty') : thing.isUnderWarranty ? t('Warranty until {day}', { day: formatDate(thing.until) }) : t('Warranty ended {day}', { day: formatDate(thing.until) })}
          </span>
          {thing.repairNumber && <span className="muted">{t('Here already: {number}', { number: thing.repairNumber })}</span>}
          {onTake && !thing.hasComeBack && (thing.isUnderWarranty || takesRepairs()) && (
            <button type="button" className="secondary" onClick={() => onTake(thing)}>
              {t('Take in {name}', { name: thing.productName })}
            </button>
          )}
        </li>
      ))}
    </ul>
  )
}

const nothing = { customerName: '', phone: '', item: '', serial: '', fault: '', accessories: '', estimate: '', promisedOn: '' }

function Intake({ thing, onForget }: { thing?: SoldThing; onForget: () => void }) {
  const locations = useLoad<Location[]>('/locations')
  const [locationId, setLocationId] = useState('')
  const [entry, setEntry] = useState(nothing)
  const [isFree, setIsFree] = useState(thing?.isUnderWarranty ?? false)
  const request = useSafeSubmit<IntakeBody, void>('repair', '/repairs', { isPersonal: true })
  const { busy, error, unanswered } = request
  const set = (field: keyof typeof nothing) => (e: { target: { value: string } }) => setEntry((all) => ({ ...all, [field]: e.target.value }))
  const done = (_: void, sent: IntakeBody & { id?: string }) => {
    rememberLink(sent.id!, sent.trackingToken)
    window.location.hash = `/repairs/${sent.id}`
  }
  const given = (field: 'accessories' | 'estimate' | 'promisedOn' | 'item' | 'serial') => (entry[field].trim() ? { [field]: entry[field].trim() } : {})
  return (
    <form
      className="card wide"
      aria-label={t('Take something in')}
      onKeyDown={keepEnter}
      onSubmit={(e) => {
        e.preventDefault()
        void request.submit(
          {
            locationId, customerName: entry.customerName, phone: entry.phone, fault: entry.fault, isUnderWarranty: Boolean(thing) && isFree, trackingToken: newToken(),
            ...(thing ? { orderLineId: thing.orderLineId } : given('item')), ...(!thing?.serial && given('serial')), ...given('accessories'), ...given('promisedOn'),
            ...(!(thing && isFree) && given('estimate')),
          },
          done,
        )
      }}
    >
      <h2>{t('Take something in')}</h2>
      {unanswered && <UnansweredNotice what={t('repair')} onRetry={() => void request.retry(done)} onDiscard={request.discard} />}
      <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} error={fieldError(error, 'locationId')} />
      {thing ? (
        <>
          <p>
            <strong>{thing.productName}</strong> {thing.options} {thing.serial && `S/N ${thing.serial}`}{' '}
            <button type="button" className="plain" onClick={onForget}>
              {t('Something else')}
            </button>
          </p>
          <label className="check">
            <input type="checkbox" checked={isFree} disabled={!thing.isUnderWarranty || !takesRepairs()} onChange={(e) => setIsFree(e.target.checked)} />{' '}
            {t('The shop repairs it for free')}{!thing.isUnderWarranty && <span className="muted"> {t('(not possible, it has no warranty any more)')}</span>}
          </label>
        </>
      ) : (
        <Field label={t('What it is')} error={fieldError(error, 'item')}>
          <input value={entry.item} onChange={set('item')} required maxLength={200} placeholder={t('Such as a laptop, silver, 14 inches')} />
        </Field>
      )}
      {!thing?.serial && (
        <Field label={t('Serial number (optional)')} error={fieldError(error, 'serial')}>
          <input value={entry.serial} onChange={set('serial')} maxLength={64} />
        </Field>
      )}
      <Field label={t('Name of the customer')} error={fieldError(error, 'customerName')}>
        <input value={entry.customerName} onChange={set('customerName')} required maxLength={100} autoComplete="off" />
      </Field>
      <Field label={t('Phone number of the customer')} error={fieldError(error, 'phone')}>
        <input value={entry.phone} onChange={set('phone')} type="tel" required maxLength={20} autoComplete="off" />
      </Field>
      <Field label={t('What is wrong')} error={fieldError(error, 'fault')}>
        <textarea value={entry.fault} onChange={set('fault')} required rows={2} maxLength={1000} />
      </Field>
      <Field label={t('What came with it (optional)')} error={fieldError(error, 'accessories')}>
        <input value={entry.accessories} onChange={set('accessories')} maxLength={500} placeholder={t('Such as a charger and a case')} />
      </Field>
      {!(thing && isFree) && (
        <Field label={t('About what it costs (optional)')} error={fieldError(error, 'estimate')}>
          <MoneyInput value={entry.estimate} onChange={(estimate) => setEntry((all) => ({ ...all, estimate }))} />
        </Field>
      )}
      <Field label={t('Promised for (optional)')} error={fieldError(error, 'promisedOn')}>
        <input type="date" value={entry.promisedOn} onChange={set('promisedOn')} />
      </Field>
      <button disabled={busy || unanswered || !locationId}>{t('Take it in')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** Looks up a warranty, takes things in, and shows what is still here. */
export function RepairsPage() {
  const user = useUser()
  const [isAll, setIsAll] = useState(false)
  const [text, setText] = useState('')
  const [search, setSearch] = useState('')
  const [asked, setAsked] = useState('')
  const [found, setFound] = useState<SoldThing[]>()
  const [thing, setThing] = useState<SoldThing>()
  const lookUp = useAction()
  const { data, error } = useLoad<RepairSummary[]>(`/repairs?open=${!isAll}&text=${encodeURIComponent(search)}`)
  const repairs = can(user, 'RepairGoods')
  return (
    <>
      <h1>{t('Repairs')}</h1>
      <form
        className="tools"
        onSubmit={(e) => {
          e.preventDefault()
          void lookUp.run(async () => setFound(await api.get<SoldThing[]>(`/warranties?text=${encodeURIComponent(asked.trim())}`)))
        }}
      >
        <Field label={t('Is it under warranty? Serial number, order number or phone number')}>
          <input type="search" value={asked} onChange={(e) => setAsked(e.target.value)} required minLength={3} maxLength={64} />
        </Field>
        <button className="secondary" disabled={lookUp.busy}>
          {t('Look it up')}
        </button>
      </form>
      <ErrorBox error={lookUp.error} />
      {found && <SoldList found={found} onTake={repairs ? (next) => { setThing(next); setFound(undefined) } : undefined} />}
      {/* What the shop promised with a sale stays, also after it stopped taking repairs. */}
      {repairs && (takesRepairs() || thing) && <Intake key={thing?.orderLineId ?? ''} thing={thing} onForget={() => setThing(undefined)} />}
      {!takesRepairs() && <p className="notice">{t('The shop only takes in what is under warranty. The owner can turn on other repairs in the shop settings.')}</p>}
      <h2>{isAll ? t('All repairs') : t('Still here')}</h2>
      <form
        className="tools"
        onSubmit={(e) => {
          e.preventDefault()
          setSearch(text.trim())
        }}
      >
        <Field label={t('Number, name, phone number or serial number')}>
          <input type="search" value={text} onChange={(e) => setText(e.target.value)} maxLength={100} />
        </Field>
        <button className="secondary">{t('Search')}</button>
        <label>
          <input type="checkbox" checked={isAll} onChange={(e) => setIsAll(e.target.checked)} />{' '}{t('Also what is finished')}
        </label>
      </form>
      <ErrorBox error={error} />
      {data?.length === 0 && <p>{search ? t('Nothing fits.') : t('Nothing is here to repair.')}</p>}
      {data && data.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Number')}</th>
                <th>{t('What it is')}</th>
                <th>{t('Customer')}</th>
                <th>{t('Status')}</th>
                <th>{t('Promised for')}</th>
                <th className="number">{t('Costs')}</th>
              </tr>
            </thead>
            <tbody>
              {data.map((r) => (
                <tr key={r.id}>
                  <td>
                    <a href={`#/repairs/${r.id}`}>{r.number}</a>
                  </td>
                  <td>
                    {r.item}
                    {r.serial && <div className="muted">S/N {r.serial}</div>}
                  </td>
                  <td>
                    {r.customer}
                    <div className="muted">{r.phone}</div>
                  </td>
                  <td>
                    <span className="state" data-tone={tones[r.status]}>
                      {statusNames[r.status]}
                    </span>
                  </td>
                  <td>
                    {r.promisedOn && formatDate(r.promisedOn)}
                    {r.isLate && <div className="field-error">{t('Late')}</div>}
                  </td>
                  <td className="number">{r.isUnderWarranty ? t('Warranty') : r.estimate && formatMoney(r.estimate, shopCurrency())}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
