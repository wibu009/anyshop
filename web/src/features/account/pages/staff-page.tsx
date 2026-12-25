import { useState } from 'react'
import type { Role, Roles, Staff } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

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
          <Field label={t('Email')} error={fieldError(error, 'email')}>
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required maxLength={254} autoComplete="off" />
          </Field>
        )}
        <Field label={t('Name')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        {!initial && (
          <Field label={t('First password. They choose their own at the first sign-in')} error={fieldError(error, 'password')}>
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
        <Field label={t('Role')} error={fieldError(error, 'roleId')}>
          <select value={roleId} onChange={(e) => setRoleId(e.target.value)} required>
            <option value="">{t('Choose…')}</option>
            {roles.map((r) => (
              <option key={r.id} value={r.id}>
                {r.name}
              </option>
            ))}
          </select>
        </Field>
        <fieldset>
          <legend>{t('Works at')}</legend>
          <label>
            <input type="checkbox" checked={allLocations} onChange={(e) => setAllLocations(e.target.checked)} />{' '}{t('All locations, also new ones')}
          </label>
          {!allLocations &&
            locations.filter((l) => !l.isClosed || initial?.locationIds.includes(l.id)).map((l) => (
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
          <button disabled={busy}>{initial ? t('Save') : t('Create account')}</button>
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
        <p>{t('Removes the passkeys of {name}, ends their sessions and gives them a new first password.', { name: staff.name })}</p>
        <Field label={t('New first password')} error={fieldError(error, 'password')}>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
            minLength={10}
            autoComplete="new-password"
          />
        </Field>
        <button disabled={busy}>{t('Reset sign-in')}</button>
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
      <h1>{t('Staff')}</h1>
      <p className="muted">
        {t('Everyone gets their own account, so the records show who did what. A {link} says what they may do.', { link: <a href="#/roles">{t('role')}</a> })}
      </p>
      <ErrorBox error={staff.error ?? roles.error ?? locations.error ?? error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Name')}</th>
              <th>{t('Email')}</th>
              <th>{t('Role')}</th>
              <th>{t('Works at')}</th>
              <th>{t('Sign-in')}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {staff.data?.map((s) => (
              <tr key={s.id}>
                <td>
                  <a href={`#/staff/${s.id}`} title={t('What {name} did', { name: s.name })}>{s.name}</a>
                </td>
                <td>{s.email}</td>
                <td>{roles.data?.roles.find((r) => r.id === s.roleId)?.name}</td>
                <td>
                  {s.allLocations
                    ? t('All locations')
                    : s.locationIds.map((id) => locations.data?.find((l) => l.id === id)?.name).join(', ')}
                </td>
                <td>
                  {s.isDisabled ? t('Closed') : s.mustChangePassword ? t('First password') : s.hasPasskey ? t('Passkey') : s.hasAuthenticator ? t('Password and code') : t('Password only')}
                </td>
                <td>
                  <button type="button" className="secondary" aria-label={t('Edit {name}', { name: s.name })} onClick={() => setOpen({ staff: s, task: 'edit' })}>
                    {t('Edit')}
                  </button>{' '}
                  <button
                    type="button"
                    className="secondary"
                    aria-label={t('Reset sign-in of {name}', { name: s.name })}
                    onClick={() => setOpen({ staff: s, task: 'reset' })}
                  >
                    {t('Reset sign-in')}
                  </button>{' '}
                  <button
                    type="button"
                    className="secondary"
                    aria-label={t('{part} the account of {name}', { part: s.isDisabled ? t('Open') : t('Close'), name: s.name })}
                    disabled={busy}
                    onClick={() =>
                      void run(async () => {
                        await api.post<Staff>(`/staff/${s.id}/${s.isDisabled ? 'enable' : 'disable'}`)
                        await staff.reload()
                      })
                    }
                  >
                    {s.isDisabled ? t('Open again') : t('Close account')}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {dialog}
      <h2>{!open ? t('New account') : open.task === 'edit' ? t('Edit {name}', { name: open.staff.name }) : t('Reset the sign-in of {name}', { name: open.staff.name })}</h2>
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
            {t('Cancel')}
          </button>
        </p>
      )}
    </>
  )
}
