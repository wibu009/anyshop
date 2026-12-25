import { sourceNames } from '../../online/sources'
import { CustomerForm } from '../customer-form'
import type { CustomerHistory } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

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
