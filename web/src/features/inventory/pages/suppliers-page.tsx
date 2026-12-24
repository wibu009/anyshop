import { can, useUser } from '../../account/user-context'
import type { Decimal } from '../../../shared/api/types'
import { formatMoney, shopCurrency } from '../../../shared/lib/format'
import { useState } from 'react'
import type { Supplier } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

function SupplierForm({ initial, onSaved }: { initial?: Supplier; onSaved: () => Promise<void> }) {
  const [name, setName] = useState(initial?.name ?? '')
  const [phone, setPhone] = useState(initial?.phone ?? '')
  const [note, setNote] = useState(initial?.note ?? '')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          if (initial) await api.put(`/suppliers/${initial.id}`, { name, phone, note, isArchived: initial.isArchived })
          else await api.post('/suppliers', { name, phone, note })
          setName('')
          setPhone('')
          setNote('')
          await onSaved()
        })
      }}
    >
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
      </Field>
      <Field label={t('Phone (optional)')} error={fieldError(error, 'phone')}>
        <input value={phone} onChange={(e) => setPhone(e.target.value)} maxLength={50} />
      </Field>
      <Field label={t('Note (optional)')} error={fieldError(error, 'note')}>
        <textarea value={note} rows={3} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
      </Field>
      <button disabled={busy}>{initial ? t('Save supplier') : t('Add supplier')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** What the shop owes each supplier. Only for people who may know it. */
function useDebts() {
  const user = useUser()
  const isShown = can(user, 'PaySuppliers', 'KeepBooks')
  const { data } = useLoad<{ supplierId: string; owed: Decimal }[]>(isShown ? '/suppliers/debts' : '/suppliers')
  return isShown ? data : undefined
}

export function SuppliersPage() {
  const user = useUser()
  const debts = useDebts()
  const mayChange = can(user, 'ReceiveGoods')
  const suppliers = useLoad<Supplier[]>('/suppliers')
  const [editing, setEditing] = useState<Supplier>()
  const { busy, error, run } = useAction()
  return (
    <>
      <h1>{t('Suppliers')}</h1>
      <ErrorBox error={suppliers.error ?? error} />
      {mayChange && (
        <p>
          <a className="button secondary" href="#/send-back">
            {t('Send goods back')}
          </a>
        </p>
      )}
      {suppliers.data?.length === 0 && <p>{t('There are no suppliers yet. You can also receive goods without one.')}</p>}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Name')}</th>
              <th>{t('Phone')}</th>
              <th>{t('Note')}</th>
              {debts && <th className="number">{t('We owe')}</th>}
              <th />
            </tr>
          </thead>
          <tbody>
            {suppliers.data?.map((s) => (
              <tr key={s.id}>
                <td>
                  {debts ? <a href={`#/supplier/${s.id}`}>{s.name}</a> : s.name}
                  {s.isArchived && <div className="muted">{t('Archived: not offered for new receipts')}</div>}
                </td>
                <td>{s.phone}</td>
                <td>{s.note}</td>
                {debts && <td className="number">{formatMoney(debts.find((d) => d.supplierId === s.id)?.owed ?? '0', shopCurrency())}</td>}
                <td>
                  {mayChange && (
                    <>
                  <button type="button" className="secondary" aria-label={t('Edit {name}', { name: s.name })} onClick={() => setEditing(s)}>
                    {t('Edit')}
                  </button>{' '}
                  <button
                    type="button"
                    className="secondary"
                    aria-label={`${s.isArchived ? t('Bring back') : t('Archive')} ${s.name}`}
                    disabled={busy}
                    onClick={() =>
                      void run(async () => {
                        await api.put(`/suppliers/${s.id}`, { ...s, isArchived: !s.isArchived })
                        await suppliers.reload()
                      })
                    }
                  >
                    {s.isArchived ? t('Bring back') : t('Archive')}
                  </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {mayChange && (
        <>
      <h2>{editing ? t('Edit {name}', { name: editing.name }) : t('New supplier')}</h2>
      <SupplierForm
        key={editing?.id ?? ''}
        initial={editing}
        onSaved={async () => {
          setEditing(undefined)
          await suppliers.reload()
        }}
      />
        </>
      )}
    </>
  )
}
