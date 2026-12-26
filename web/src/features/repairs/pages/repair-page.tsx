import { useRef, useState } from 'react'
import { linkOf, rememberLink } from '../links'
import { RepairSlip } from '../repair-slip'
import { statusNames, tones, type Repair, type RepairStatus } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatDate, formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { newToken } from '../../../shared/lib/token'
import { formatQuantity, readQuantity } from '../../../shared/lib/units'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface Props {
  repair: Repair
  onChanged: () => void
}

const next: RepairStatus[] = ['Working', 'WaitingForParts', 'WaitingForCustomer', 'Ready']

function StepForm({ repair, onChanged }: Props) {
  const { id, status, estimate, promisedOn, isUnderWarranty } = repair.summary
  const [to, setTo] = useState<RepairStatus>(status === 'Received' || status === 'WaitingForParts' ? 'Working' : 'Ready')
  const [note, setNote] = useState('')
  const [price, setPrice] = useState(estimate ?? '')
  const [day, setDay] = useState(promisedOn ?? '')
  const [isCovered, setIsCovered] = useState(isUnderWarranty)
  // The same step again has the same ID, and another one a new ID, also after an answer that got lost.
  const sent = useRef({ text: '', id: '' })
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        const step = { status: to, isUnderWarranty: isCovered, ...(note.trim() && { note: note.trim() }), ...(price.trim() && !isCovered && { estimate: price }), ...(day && { promisedOn: day }) }
        const text = JSON.stringify(step)
        if (sent.current.text !== text) sent.current = { text, id: crypto.randomUUID() }
        void run(async () => {
          await api.post<void>(`/repairs/${id}/steps`, { id: sent.current.id, ...step })
          onChanged()
        })
      }}
    >
      <h3>{t('How far is it?')}</h3>
      <Field label={t('What happens now')} error={fieldError(error, 'status')}>
        <select value={to} onChange={(e) => setTo(e.target.value as RepairStatus)}>
          {next.map((key) => (
            <option key={key} value={key}>
              {statusNames[key]}
            </option>
          ))}
        </select>
      </Field>
      {isUnderWarranty && (
        <label className="check">
          <input type="checkbox" checked={!isCovered} onChange={(e) => setIsCovered(!e.target.checked)} />{' '}{t('The warranty does not cover it after all. Say why below')}
        </label>
      )}
      {!isCovered && (
        <Field label={t('About what it costs (optional)')} error={fieldError(error, 'estimate')}>
          <MoneyInput value={price} onChange={setPrice} />
        </Field>
      )}
      <Field label={t('Promised for (optional)')} error={fieldError(error, 'promisedOn')}>
        <input type="date" value={day} onChange={(e) => setDay(e.target.value)} />
      </Field>
      <Field label={isUnderWarranty && !isCovered ? t('Why the warranty does not cover it') : t('Words for the customer (optional)')} error={fieldError(error, 'note')}>
        <textarea required={isUnderWarranty && !isCovered} value={note} onChange={(e) => setNote(e.target.value)} rows={2} maxLength={500} />
      </Field>
      {to === 'WaitingForCustomer' && <p className="muted">{t('The customer can agree or say no on the page of the link.')}</p>}
      <button disabled={busy}>{t('Save the step')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function PartsForm({ repair, onChanged }: Props) {
  const catalog = useCatalog()
  const [variantId, setVariantId] = useState('')
  const [amount, setAmount] = useState('')
  const request = useSafeSubmit<{ goods: object[] }, void>(`parts of repair ${repair.summary.id}`, `/repairs/${repair.summary.id}/parts`)
  const { busy, error, unanswered } = request
  const { hasSerials } = catalog.find(variantId) ?? {}
  const done = () => {
    setAmount('')
    onChanged()
  }
  return (
    <details>
      <summary>{t('Use parts from the stock that the customer does not pay for')}</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void request.submit({ goods: [hasSerials ? { variantId, serial: amount } : { variantId, quantity: readQuantity(amount) }] }, done)
        }}
      >
        <p className="muted">{t('They leave the stock at the cost of the shop. What the customer pays for belongs into the sale instead.')}</p>
        {unanswered && <UnansweredNotice what={t('parts')} onRetry={() => void request.retry(done)} onDiscard={request.discard} />}
        <Field label={t('Product')}>
          <select value={variantId} onChange={(e) => { setVariantId(e.target.value); setAmount('') }} required>
            <option value="">{t('Choose…')}</option>
            {catalog.stocked.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name} ({v.sku})
              </option>
            ))}
          </select>
        </Field>
        <Field label={hasSerials ? t('Serial number') : t('Quantity')} error={fieldError(error, hasSerials ? 'goods.0.serial' : 'goods.0.quantity')}>
          <input value={amount} onChange={(e) => setAmount(e.target.value)} required inputMode={hasSerials ? 'text' : 'decimal'} />
        </Field>
        <button disabled={busy || unanswered}>{t('Use it')}</button>
        <ErrorBox error={error ?? catalog.error} />
      </form>
    </details>
  )
}

function CloseForm({ repair, onChanged }: Props) {
  const { id, status, isUnderWarranty } = repair.summary
  const [reason, setReason] = useState('')
  const sent = useRef({ text: '', id: '' })
  const { busy, error, run } = useAction()
  const isReady = status === 'Ready'
  const close = (isRepaired: boolean) =>
    void run(async () => {
      const text = `${isRepaired} ${reason.trim()}`
      if (sent.current.text !== text) sent.current = { text, id: crypto.randomUUID() }
      await api.post<void>(`/repairs/${id}/close`, { id: sent.current.id, isRepaired, ...(reason.trim() && { reason }) })
      onChanged()
    })
  return (
    <section className="card">
      <h3>{t('The customer picks it up')}</h3>
      <Field label={isReady && isUnderWarranty ? t('Words for the customer (optional)') : isReady ? t('Why it costs nothing') : t('Why it goes back without a repair (optional)')} error={fieldError(error, 'reason')}>
        <input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
      </Field>
      {isReady ? (
        <button type="button" className={isUnderWarranty ? undefined : 'secondary'} disabled={busy} onClick={() => close(true)}>
          {t('Hand it over for free')}
        </button>
      ) : (
        <button type="button" className="secondary" disabled={busy} onClick={() => confirm(t('Give it back without a repair?')) && close(false)}>
          {t('Give it back without a repair')}
        </button>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

function Slip({ repair }: { repair: Repair }) {
  const { id } = repair.summary
  const [link, setLink] = useState(() => linkOf(id))
  const [isCopied, setIsCopied] = useState(false)
  const { busy, error, run } = useAction()
  if (!link)
    return (
      <p>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          onClick={() =>
            confirm(t('Make a new slip? The code on the old one stops working.')) &&
            void run(async () => {
              const trackingToken = newToken()
              await api.post<void>(`/repairs/${id}/link`, { trackingToken })
              rememberLink(id, trackingToken)
              setLink(linkOf(id))
            })
          }
        >
          {t('Make a new slip')}
        </button>
        <ErrorBox error={error} />
      </p>
    )
  return (
    <section className="card no-print">
      <h2>{t('For the customer')}</h2>
      <Field label={t('With this link, the customer sees how far it is')}>
        <input readOnly value={link} onFocus={(e) => e.target.select()} />
      </Field>
      <p>
        <button type="button" onClick={() => window.print()}>
          {t('Print the slip')}
        </button>{' '}
        <button type="button" className="secondary" onClick={() => void navigator.clipboard?.writeText(link).then(() => setIsCopied(true))}>
          {isCopied ? t('Copied') : t('Copy the link')}
        </button>
      </p>
      <p className="muted">{t('Print or copy it now. It is not shown again.')}</p>
    </section>
  )
}

function Forget({ id, onDone }: { id: string; onDone: () => void }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <details>
      <summary>{t('Remove the personal details')}</summary>
      <p className="muted">{t('If the customer asks for it. Name, phone number and everything that people wrote go away. What was repaired stays.')}</p>
      <button
        type="button"
        className="secondary"
        disabled={busy}
        onClick={() => confirm(t('Remove everything that names this person? This cannot be undone.')) && void run(async () => (await api.post<void>(`/repairs/${id}/remove-contact`), onDone()))}
      >
        {t('Remove them')}
      </button>
      <ErrorBox error={error} />
      {dialog}
    </details>
  )
}

export function RepairPage({ id }: { id: string }) {
  const user = useUser()
  const { data: repair, error, reload } = useLoad<Repair>(`/repairs/${id}`)
  if (!repair) return <ErrorBox error={error} />
  const { summary } = repair
  const link = linkOf(id)
  const works = !repair.closedAt && can(user, 'RepairGoods')
  const props = { repair, onChanged: () => void reload() }
  return (
    <>
      {/* On paper there is only the slip. */}
      {link && !repair.closedAt && <div className="print-only"><RepairSlip repair={repair} link={link} /></div>}
      <div className="no-print">
        <h1>
          {t('Repair {number}', { number: summary.number })}{' '}
          <span className="state" data-tone={tones[summary.status]}>
            {statusNames[summary.status]}
          </span>
        </h1>
        <dl>
          <dt>{t('What it is')}</dt>
          <dd>
            {summary.item} {summary.serial && <span className="muted">S/N {summary.serial}</span>}
          </dd>
          <dt>{t('Customer')}</dt>
          <dd>
            {summary.customer} {!repair.isRemoved && (repair.isMasked ? summary.phone : <a href={`tel:${summary.phone}`}>{summary.phone}</a>)}
          </dd>
          {repair.fault && (
            <>
              <dt>{t('What is wrong')}</dt>
              <dd className="lines">{repair.fault}</dd>
            </>
          )}
          {repair.accessories && (
            <>
              <dt>{t('Came with it')}</dt>
              <dd>{repair.accessories}</dd>
            </>
          )}
          {repair.orderId && (
            <>
              <dt>{t('Sold with')}</dt>
              <dd>
                <a href={`#/orders/${repair.orderId}`}>{repair.orderNumber}</a>
              </dd>
            </>
          )}
          <dt>{t('Costs')}</dt>
          <dd>{summary.isUnderWarranty ? t('Nothing, it is under warranty') : summary.estimate ? t('About {amount}', { amount: formatMoney(summary.estimate, shopCurrency()) }) : t('Nobody has said it yet')}</dd>
          {repair.saleId && (
            <>
              <dt>{t('Paid with')}</dt>
              <dd>
                <a href={`#/orders/${repair.saleId}`}>{repair.saleNumber}</a>
              </dd>
            </>
          )}
          {summary.promisedOn && (
            <>
              <dt>{t('Promised for')}</dt>
              <dd>
                {formatDate(summary.promisedOn)} {summary.isLate && <span className="field-error">{t('Late')}</span>}
              </dd>
            </>
          )}
        </dl>
        {/* Also for a cashier who repairs nothing. */}
        {summary.status === 'Ready' && !summary.isUnderWarranty && can(user, 'Sell') && (
          <p>
            <a className="button" href={`#/sell/${id}`}>
              {t('Take the money and hand it over')}
            </a>
          </p>
        )}
        {works && <Slip key={id} repair={repair} />}
        {works && (
          <div className="columns">
            <StepForm key={repair.steps.length} {...props} />
            <CloseForm key={summary.status} {...props} />
          </div>
        )}
        {works && <PartsForm {...props} />}
        {repair.parts.length > 0 && (
          <>
            <h2>{t('Parts at the cost of the shop')}</h2>
            <ul>
              {repair.parts.map((part) => (
                <li key={part.id}>
                  {formatQuantity(part.quantity, part.unit)} × {part.name} {part.serial && <span className="muted">S/N {part.serial}</span>}
                </li>
              ))}
            </ul>
          </>
        )}
        <h2>{t('What happened')}</h2>
        <ol className="repair-steps">
          {[...repair.steps].reverse().map((step) => (
            <li key={step.id}>
              <strong>{statusNames[step.status]}</strong>
              <div className="muted">
                {formatTime(step.at)}, <ActorName actor={step.actor} />
              </div>
              {step.estimate && <div>{t('About {amount}', { amount: formatMoney(step.estimate, shopCurrency()) })}</div>}
              {step.note && <p className="lines">{step.note}</p>}
            </li>
          ))}
        </ol>
        {repair.closedAt && !repair.isRemoved && can(user, 'ViewContacts') && <Forget id={id} onDone={() => void reload()} />}
      </div>
    </>
  )
}
