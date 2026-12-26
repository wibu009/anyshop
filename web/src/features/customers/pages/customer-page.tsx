import { useState } from 'react'
import { sourceNames } from '../../online/sources'
import { CustomerForm } from '../customer-form'
import type { CustomerHistory } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime, hasAccounts, shopCurrency } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

/** The customer shows a code from the web shop, so both are the same person for sure. */
function WebAccount({ id, email, onDone }: { id: string; email: string | null; onDone: () => Promise<void> }) {
  const user = useUser()
  const [code, setCode] = useState('')
  const { busy, error, run } = useAction()
  return (
    <div className="card">
      <h2>{t('Account in the web shop')}</h2>
      {email ? (
        <>
          <p>{t('Connected with {email}. The customer sees points, purchases and group prices there.', { email })}</p>
          {can(user, 'ManageCustomers') && (
            <button type="button" className="secondary" disabled={busy} onClick={() => confirm(t('Disconnect the account from this customer?')) && void run(async () => (await api.post<void>(`/customers/${id}/account/remove`, {}), onDone()))}>
              {t('Disconnect')}
            </button>
          )}
        </>
      ) : (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            void run(async () => (await api.post<void>(`/customers/${id}/account`, { code }), onDone()))
          }}
        >
          <Field label={t('The code that the customer shows you')} error={fieldError(error, 'code')}>
            <input value={code} onChange={(e) => setCode(e.target.value)} required maxLength={12} autoComplete="off" />
          </Field>
          <button disabled={busy}>{t('Connect')}</button>
        </form>
      )}
      <ErrorBox error={error} />
    </div>
  )
}

function Forget({ id, onDone }: { id: string; onDone: () => Promise<void> }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <details>
      <summary>{t('Remove the personal details')}</summary>
      <p className="muted">{t('If the customer asks for it. Name, phone number and addresses go away here and in all orders. The orders and their amounts stay.')}</p>
      <button
        type="button"
        className="secondary"
        disabled={busy}
        onClick={() =>
          confirm(t('Remove everything that names this person? This cannot be undone.')) &&
          void run(async () => {
            await api.post<void>(`/customers/${id}/remove`)
            await onDone()
          })
        }
      >
        {t('Remove them')}
      </button>
      <ErrorBox error={error} />
      {dialog}
    </details>
  )
}

const pointKinds: Record<CustomerHistory['pointMoves'][number]['kind'], string> = { Earned: t('Earned'), Spent: t('Used'), TakenBack: t('Goods came back'), GivenBack: t('Given back with returned goods'), Corrected: t('Changed by a person') }

/** What happened to the points, and a way to correct them (rule 7.10). */
function Points({ id, data, onDone }: { id: string; data: CustomerHistory; onDone: () => Promise<void> }) {
  const [points, setPoints] = useState('')
  const [reason, setReason] = useState('')
  const [requestId, setRequestId] = useState(() => crypto.randomUUID())
  const user = useUser()
  const { busy, error, run } = useAction()
  return (
    <>
      <h2>{t('Points')}</h2>
      <p className="total">{formatNumber(String(data.points))}</p>
      <ul className="moves" aria-label={t('What happened to the points')}>
        {data.pointMoves.map((m) => (
          <li key={m.id}>
            <span>
              {m.orderId ? <a href={`#/orders/${m.orderId}`}>{pointKinds[m.kind]}</a> : pointKinds[m.kind]}
              {m.reason && `: ${m.reason}`}
              <small className="muted">
                {formatTime(m.createdAt)}, <ActorName actor={m.actor} />
              </small>
            </span>
            <strong>{m.points > 0 ? `+${formatNumber(String(m.points))}` : formatNumber(String(m.points))}</strong>
          </li>
        ))}
      </ul>
      {!data.isRemoved && user.type === 'Human' && (
        <details>
          <summary>{t('Change the points')}</summary>
          <form
            onSubmit={(e) => {
              e.preventDefault()
              void run(async () => {
                await api.post<void>(`/customers/${id}/points`, { id: requestId, points: Number(points), reason })
                setPoints('')
                setReason('')
                setRequestId(crypto.randomUUID())
                await onDone()
              })
            }}
          >
            <Field label={t('How many more, or −50 to take 50 away')} error={fieldError(error, 'points')}>
              <input value={points} onChange={(e) => setPoints(e.target.value.replace('−', '-'))} inputMode="text" pattern="-?[0-9]{1,10}" required />
            </Field>
            <Field label={t('Reason')} error={fieldError(error, 'reason')}>
              <input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={200} required />
            </Field>
            <button disabled={busy}>{t('Save the points')}</button>
            <ErrorBox error={error} />
          </form>
        </details>
      )}
    </>
  )
}

/** One person: what they bought at the counter and in the web shop, and what they have to pay. */
export function CustomerPage({ id }: { id: string }) {
  const user = useUser()
  const { data, error, reload } = useLoad<CustomerHistory>(`/customers/${id}`)
  if (!data) return <ErrorBox error={error} />
  const { customer } = data
  return (
    <>
      <h1>{data.isRemoved ? t('Removed customer') : customer.name}</h1>
      <ErrorBox error={error} />
      <p className="muted">{[customer.phone, customer.note].filter(Boolean).join(', ')}</p>
      {customer.due !== '0' && (
        <p className="total">
          {t('Has to pay {due}', { due: formatMoney(customer.due, shopCurrency()) })}{' '}
          {can(user, 'Sell') && (
            <a className="button" href={`#/pay/${id}`}>
              {t('Take the money')}
            </a>
          )}
        </p>
      )}
      <h2>{t('Orders')}</h2>
      {data.orders.length === 0 && <p>{t('Nothing at the locations where you work.')}</p>}
      {data.orders.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Number')}</th>
                <th>{t('Time')}</th>
                <th>{t('From')}</th>
                <th>{t('State')}</th>
                <th className="number">{t('Total')}</th>
                <th className="number">{t('Has to pay')}</th>
              </tr>
            </thead>
            <tbody>
              {data.orders.map((o) => (
                <tr key={o.id}>
                  <td>
                    <a href={`#/orders/${o.id}`}>{o.number}</a>
                  </td>
                  <td>{formatTime(o.createdAt)}</td>
                  <td>{o.source ? sourceNames[o.source] : t('Counter')}</td>
                  <td>{say(o.status)}</td>
                  <td className="number">{formatMoney(o.total, o.currency)}</td>
                  <td className="number">{o.due === '0' ? '—' : formatMoney(o.due, o.currency)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data.orderCount > data.orders.length && <p className="muted">{t('These are the newest of {count} orders.', { count: data.orderCount })}</p>}
      {!data.isRemoved && <p className="muted">{t('Online orders are here because of the phone number, which nobody checks.')}</p>}
      {data.payments.length > 0 && (
        <>
          <h2>{t('Paid later')}</h2>
          <ul>
            {data.payments.map((p) => (
              <li key={p.id}>
                {formatTime(p.createdAt)}: {formatMoney(p.amount, shopCurrency())}, <ActorName actor={p.actor} />
              </li>
            ))}
          </ul>
        </>
      )}
      {(data.pointMoves.length > 0 || data.usesPoints) && <Points id={id} data={data} onDone={reload} />}
      {!data.isRemoved && (data.accountEmail || hasAccounts()) && <WebAccount id={id} email={data.accountEmail} onDone={reload} />}
      {!data.isRemoved && !data.isMasked && (
        <div className="card">
          <h2>{t('Change this customer')}</h2>
          <CustomerForm key={`${customer.name} ${customer.phone} ${customer.note} ${customer.creditLimit}`} initial={customer} onSaved={reload} />
        </div>
      )}
      {!data.isRemoved && can(user, 'ViewContacts') && <Forget id={id} onDone={reload} />}
    </>
  )
}
