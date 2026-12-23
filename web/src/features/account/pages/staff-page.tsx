import { useState } from 'react'
import type { Role, Roles, Staff } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

function StaffForm(props: { initial?: Staff; roles: Role[]; locations: Location[]; onSaved: () => Promise<void> }) {
  const { initial, roles, locations, onSaved } = props
  const [email, setEmail] = useState('')
  const [name, setName] = useState(initial?.name ?? '')
  const [password, setPassword] = useState('')
  const [roleId, setRoleId] = useState(initial?.roleId ?? '')
  const [allLocations, setAllLocations] = useState(initial?.allLocations ?? false)
  const [locationIds, setLocationIds] = useState(initial?.locationIds ?? [])
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const work = { name, roleId, allLocations, locationIds }
            if (initial) await api.put<Staff>(`/staff/${initial.id}`, work)
            else await api.post<Staff>('/staff', { ...work, email, password })
            await onSaved()
          })
        }}
      >
        {!initial && (
          <Field label="Email" error={fieldError(error, 'email')}>
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required maxLength={254} autoComplete="off" />
          </Field>
        )}
        <Field label="Name" error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        {!initial && (
          <Field label="First password. They choose their own at the first sign-in" error={fieldError(error, 'password')}>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
              minLength={10}
              autoComplete="new-password"
            />
          </Field>
        )}
        <Field label="Role" error={fieldError(error, 'roleId')}>
          <select value={roleId} onChange={(e) => setRoleId(e.target.value)} required>
            <option value="">Choose…</option>
            {roles.map((r) => (
              <option key={r.id} value={r.id}>
                {r.name}
              </option>
            ))}
          </select>
        </Field>
        <fieldset>
          <legend>Works at</legend>
          <label>
            <input type="checkbox" checked={allLocations} onChange={(e) => setAllLocations(e.target.checked)} /> All locations, also
            new ones
          </label>
          {!allLocations &&
            locations.map((l) => (
              <div key={l.id}>
                <label>
                  <input
                    type="checkbox"
                    checked={locationIds.includes(l.id)}
                    onChange={(e) =>
                      setLocationIds((all) => (e.target.checked ? [...all, l.id] : all.filter((id) => id !== l.id)))
                    }
                  />{' '}
                  {l.name}
                </label>
              </div>
            ))}
        </fieldset>
        <p>
          <button disabled={busy}>{initial ? 'Save' : 'Create account'}</button>
        </p>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}

function ResetForm({ staff, onDone }: { staff: Staff; onDone: () => Promise<void> }) {
  const [password, setPassword] = useState('')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<Staff>(`/staff/${staff.id}/reset`, { password })
            await onDone()
          })
        }}
      >
        <p>Removes the passkeys of {staff.name}, ends their sessions and gives them a new first password.</p>
        <Field label="New first password" error={fieldError(error, 'password')}>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
            minLength={10}
            autoComplete="new-password"
          />
        </Field>
        <button disabled={busy}>Reset sign-in</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}

export function StaffPage() {
  const staff = useLoad<Staff[]>('/staff')
  const roles = useLoad<Roles>('/roles')
  const locations = useLoad<Location[]>('/locations')
  const [open, setOpen] = useState<{ staff: Staff; task: 'edit' | 'reset' }>()
  const { busy, error, run, dialog } = useSensitiveAction()
  const done = async () => {
    setOpen(undefined)
    await staff.reload()
  }

  return (
    <>
      <h1>Staff</h1>
      <p className="muted">
        Everyone gets their own account, so the records show who did what. A <a href="#/roles">role</a> says what they may do.
      </p>
      <ErrorBox error={staff.error ?? roles.error ?? locations.error ?? error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>Email</th>
              <th>Role</th>
              <th>Works at</th>
              <th>Sign-in</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {staff.data?.map((s) => (
              <tr key={s.id}>
                <td>{s.name}</td>
                <td>{s.email}</td>
                <td>{roles.data?.roles.find((r) => r.id === s.roleId)?.name}</td>
                <td>
                  {s.allLocations
                    ? 'All locations'
                    : s.locationIds.map((id) => locations.data?.find((l) => l.id === id)?.name).join(', ')}
                </td>
                <td>
                  {s.isDisabled ? 'Closed' : s.mustChangePassword ? 'First password' : s.hasPasskey ? 'Passkey' : 'Password only'}
                </td>
                <td>
                  <button type="button" className="secondary" aria-label={`Edit ${s.name}`} onClick={() => setOpen({ staff: s, task: 'edit' })}>
                    Edit
                  </button>{' '}
                  <button
                    type="button"
                    className="secondary"
                    aria-label={`Reset sign-in of ${s.name}`}
                    onClick={() => setOpen({ staff: s, task: 'reset' })}
                  >
                    Reset sign-in
                  </button>{' '}
                  <button
                    type="button"
                    className="secondary"
                    aria-label={`${s.isDisabled ? 'Open' : 'Close'} the account of ${s.name}`}
                    disabled={busy}
                    onClick={() =>
                      void run(async () => {
                        await api.post<Staff>(`/staff/${s.id}/${s.isDisabled ? 'enable' : 'disable'}`)
                        await staff.reload()
                      })
                    }
                  >
                    {s.isDisabled ? 'Open again' : 'Close account'}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {dialog}
      <h2>{!open ? 'New account' : open.task === 'edit' ? `Edit ${open.staff.name}` : `Reset the sign-in of ${open.staff.name}`}</h2>
      {open?.task === 'reset' ? (
        <ResetForm key={open.staff.id} staff={open.staff} onDone={done} />
      ) : (
        // Only once everything is there: a new key would empty what someone is typing.
        staff.data &&
        roles.data &&
        locations.data && (
          <StaffForm
            key={open?.staff.id ?? `new-${staff.data.length}`}
            initial={open?.staff}
            roles={roles.data.roles}
            locations={locations.data}
            onSaved={done}
          />
        )
      )}
      {open && (
        <p>
          <button type="button" className="secondary" onClick={() => setOpen(undefined)}>
            Cancel
          </button>
        </p>
      )}
    </>
  )
}
