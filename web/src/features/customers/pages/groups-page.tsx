import { useState } from 'react'
import type { CustomerGroup } from '../types'
import { can, useUser } from '../../account/user-context'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

function GroupForm({ initial, onDone }: { initial?: CustomerGroup; onDone: () => void }) {
  const [id] = useState(() => initial?.id ?? crypto.randomUUID())
  const [name, setName] = useState(initial?.name ?? '')
  const [percent, setPercent] = useState(initial?.percent ?? '0')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <form
      className="card"
      aria-label={initial ? t('Change the group {name}', { name: initial.name }) : t('New group')}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put(`/customer-groups/${id}`, { name, percent })
          onDone()
        })
      }}
    >
      <h2>{initial ? t('Change the group {name}', { name: initial.name }) : t('New group')}</h2>
      <Field label={t('Name, such as resellers')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={60} />
      </Field>
      <Field label={t('Pays less for everything, in percent')} error={fieldError(error, 'percent')}>
        <input type="number" value={percent} onChange={(e) => setPercent(e.target.value)} min={0} max={99.99} step={0.01} required />
      </Field>
      <p className="muted">{t('A product with a price of its own for the group keeps that price. You find it on the page of the product.')}</p>
      <button disabled={busy}>{t('Save the group')}</button>
      <ErrorBox error={error} />
      {dialog}
    </form>
  )
}

/** Groups of customers who pay other prices. */
export function GroupsPage() {
  const user = useUser()
  const { data, error, reload } = useLoad<CustomerGroup[]>('/customer-groups')
  const [changing, setChanging] = useState<CustomerGroup>()
  // An empty form after every change.
  const [turn, setTurn] = useState(0)
  const removal = useSensitiveAction()
  const mayChange = can(user, 'ManageProducts')
  const done = () => {
    setChanging(undefined)
    setTurn((n) => n + 1)
    void reload()
  }
  return (
    <>
      <h1>{t('Groups of customers')}</h1>
      <p className="muted">{t('For customers who pay other prices, such as resellers. Choose the group on the page of the customer.')}</p>
      <ErrorBox error={error ?? removal.error} />
      {removal.dialog}
      {data?.length === 0 && <p>{t('There are no groups yet. Everybody pays the same.')}</p>}
      {data && data.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Name')}</th>
                <th className="number">{t('Pays less')}</th>
                <th className="number">{t('Customers')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {data.map((group) => (
                <tr key={group.id}>
                  <td>{group.name}</td>
                  <td className="number">{group.percent === '0' ? '—' : `${formatNumber(group.percent)}%`}</td>
                  <td className="number">{group.customers}</td>
                  <td>
                    {mayChange && (
                      <>
                        <button type="button" className="secondary" aria-label={t('Edit {name}', { name: group.name })} onClick={() => setChanging(group)}>
                          {t('Edit')}
                        </button>{' '}
                        <button
                          type="button"
                          className="secondary"
                          aria-label={t('Remove {name}', { name: group.name })}
                          disabled={removal.busy}
                          onClick={() =>
                            confirm(t('Remove the group {name}? Its customers pay normal prices then, and its prices are gone.', { name: group.name })) &&
                            void removal.run(async () => (await api.post(`/customer-groups/${group.id}/remove`), done()))
                          }
                        >
                          {t('Remove')}
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {mayChange && <GroupForm key={changing?.id ?? turn} initial={changing} onDone={done} />}
    </>
  )
}
