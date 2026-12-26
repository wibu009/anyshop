import { useState } from 'react'
import type { Customer, CustomerGroup } from './types'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { t } from '../../shared/i18n/t'

/** Whose prices a customer pays. Nothing if the shop has no groups. */
function GroupSelect({ value, onChange, error }: { value: string; onChange: (id: string) => void; error?: string }) {
  const { data } = useLoad<CustomerGroup[]>('/customer-groups')
  if (!data?.length) return null
  return (
    <Field label={t('Pays the prices of')} error={error}>
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">{t('Everybody')}</option>
        {data.map((group) => (
          <option key={group.id} value={group.id}>
            {group.name}
          </option>
        ))}
      </select>
    </Field>
  )
}

/** The parts of a form are not a form, because at the counter they are inside of the sale. */
export function CustomerForm({ initial, name: firstName = '', onSaved, onCancel }: { initial?: Customer; name?: string; onSaved: (customer: { id: string; name: string }) => void | Promise<void>; onCancel?: () => void }) {
  const user = useUser()
  const mayManage = can(user, 'ManageCustomers')
  const [id, setId] = useState(() => initial?.id ?? crypto.randomUUID())
  const [name, setName] = useState(initial?.name ?? firstName)
  const [phone, setPhone] = useState(initial?.phone ?? '')
  const [note, setNote] = useState(initial?.note ?? '')
  const [limit, setLimit] = useState(initial && initial.creditLimit !== '0' ? initial.creditLimit : '')
  const [groupId, setGroupId] = useState(initial?.groupId ?? '')
  const { busy, error, run } = useAction()
  const save = () =>
    void run(async () => {
      await api.put(`/customers/${id}`, { name, phone, ...(mayManage && { note, creditLimit: limit.trim() || '0', ...(groupId && { groupId }) }) })
      const saved = { id, name: name.trim() }
      if (!initial) {
        setId(crypto.randomUUID())
        setName('')
        setPhone('')
        setNote('')
        setLimit('')
        setGroupId('')
      }
      await onSaved(saved)
    })
  const enter = (e: { key: string; preventDefault: () => void; stopPropagation: () => void }) => {
    if (e.key !== 'Enter') return
    // Otherwise it would complete the sale around it.
    e.preventDefault()
    e.stopPropagation()
    save()
  }
  return (
    <div className="customer-form" role="group" aria-label={initial ? t('Change this customer') : t('New customer')}>
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} onKeyDown={enter} maxLength={100} autoComplete="off" />
      </Field>
      <Field label={t('Phone number')} error={fieldError(error, 'phone')}>
        <input value={phone} onChange={(e) => setPhone(e.target.value)} onKeyDown={enter} maxLength={20} inputMode="tel" autoComplete="off" />
      </Field>
      {mayManage && (
        <>
          <Field label={t('May owe at most (optional)')} error={fieldError(error, 'creditLimit')}>
            <MoneyInput value={limit} onChange={setLimit} />
          </Field>
          <GroupSelect value={groupId} onChange={setGroupId} error={fieldError(error, 'groupId')} />
          <Field label={t('Note for the shop (optional)')} error={fieldError(error, 'note')}>
            <input value={note} onChange={(e) => setNote(e.target.value)} onKeyDown={enter} maxLength={500} />
          </Field>
        </>
      )}
      <button type="button" className="secondary" disabled={busy || !name.trim() || !phone.trim()} onClick={save}>
        {initial ? t('Save the customer') : t('Add the customer')}
      </button>{' '}
      {onCancel && (
        <button type="button" className="plain" onClick={onCancel}>
          {t('Cancel')}
        </button>
      )}
      <ErrorBox error={error} />
    </div>
  )
}
