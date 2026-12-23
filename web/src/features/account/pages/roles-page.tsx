import { useState } from 'react'
import { permissionNames } from '../permissions'
import type { Role, Roles } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'

function RoleForm({ initial, permissions, onSaved }: { initial?: Role; permissions: string[]; onSaved: () => Promise<void> }) {
  const [name, setName] = useState(initial?.name ?? '')
  const [chosen, setChosen] = useState(initial?.permissions ?? [])
  const [maxDiscountPercent, setMaxDiscountPercent] = useState(initial?.maxDiscountPercent ?? '0')
  const [maxRefund, setMaxRefund] = useState(initial?.maxRefund ?? '')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const role = { name, permissions: chosen, maxDiscountPercent, maxRefund: maxRefund || null }
            if (initial) await api.put<Role>(`/roles/${initial.id}`, role)
            else await api.post<Role>('/roles', role)
            await onSaved()
          })
        }}
      >
        <Field label="Name of the role" error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <fieldset>
          <legend>May do</legend>
          {permissions.map((permission) => (
            <div key={permission}>
              <label>
                <input
                  type="checkbox"
                  checked={chosen.includes(permission)}
                  onChange={(e) =>
                    setChosen((all) => (e.target.checked ? [...all, permission] : all.filter((p) => p !== permission)))
                  }
                />{' '}
                {permissionNames[permission] ?? permission}
              </label>
            </div>
          ))}
        </fieldset>
        <Field label="Largest discount on one sale, in percent" error={fieldError(error, 'maxDiscountPercent')}>
          <input value={maxDiscountPercent} onChange={(e) => setMaxDiscountPercent(e.target.value)} required inputMode="decimal" />
        </Field>
        <Field label="Most cash to pay back for one return (empty for no limit)" error={fieldError(error, 'maxRefund')}>
          <MoneyInput value={maxRefund} onChange={setMaxRefund} />
        </Field>
        <button disabled={busy}>{initial ? 'Save role' : 'Create role'}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}

export function RolesPage() {
  const roles = useLoad<Roles>('/roles')
  const [editing, setEditing] = useState<Role>()
  return (
    <>
      <h1>Roles</h1>
      <p className="muted">A change counts from the next click of everyone with the role. Only you, the owner, can change roles.</p>
      <ErrorBox error={roles.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Role</th>
              <th>May do</th>
              <th className="number">Largest discount</th>
              <th className="number">Largest refund</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {roles.data?.roles.map((r) => (
              <tr key={r.id}>
                <td>{r.name}</td>
                <td>{r.permissions.map((p) => permissionNames[p] ?? p).join('; ') || 'Nothing'}</td>
                <td className="number">{formatNumber(r.maxDiscountPercent)}%</td>
                <td className="number">{r.maxRefund ? formatMoney(r.maxRefund, shopCurrency()) : 'No limit'}</td>
                <td>
                  <button type="button" className="secondary" aria-label={`Edit ${r.name}`} onClick={() => setEditing(r)}>
                    Edit
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h2>{editing ? `Edit ${editing.name}` : 'New role'}</h2>
      {roles.data && (
        <RoleForm
          key={editing?.id ?? `new-${roles.data.roles.length}`}
          initial={editing}
          permissions={roles.data.permissions}
          onSaved={async () => {
            setEditing(undefined)
            await roles.reload()
          }}
        />
      )}
      {editing && (
        <p>
          <button type="button" className="secondary" onClick={() => setEditing(undefined)}>
            Cancel
          </button>
        </p>
      )}
    </>
  )
}
