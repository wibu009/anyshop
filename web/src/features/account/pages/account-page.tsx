import { useState } from 'react'
import { NewPasswordForm } from '../new-password-form'
import { OutcomeNotice } from '../outcome-notice'
import { canUsePasskeys, createPasskey } from '../passkeys'
import type { ChangeOutcome, Passkey } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import { useUser } from '../user-context'
import { DisplayForm } from '../../../admin/display-form'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

export function AccountPage({ onChanged }: { onChanged: () => Promise<void> }) {
  const user = useUser()
  const passkeys = useLoad<Passkey[]>('/auth/passkeys')
  const { busy, error, run, dialog } = useSensitiveAction()
  const [name, setName] = useState('')
  const [outcome, setOutcome] = useState<ChangeOutcome>()
  const [isAlone, setIsAlone] = useState(false)
  const change = (work: () => Promise<ChangeOutcome>) => {
    setOutcome(undefined)
    void run(async () => {
      setOutcome(await work())
      setName('')
      await passkeys.reload()
      await onChanged()
    })
  }

  return (
    <>
      <h1>My account</h1>
      <dl>
        <dt>Email</dt>
        <dd>{user.email}</dd>
        <dt>Name</dt>
        <dd>{user.name}</dd>
        <dt>Role</dt>
        <dd>{user.isOwner ? 'Owner' : user.role}</dd>
      </dl>

      <h2>Passkeys</h2>
      <p className="muted">
        A passkey signs you in with your fingerprint, your face or the code of your device. It cannot be guessed, and it does
        not work on a fake page. Once you have one, your password alone no longer opens this account. Add a second device, so
        that losing one does not lock you out.
      </p>
      <ErrorBox error={passkeys.error} />
      {passkeys.data?.length === 0 && <p className="warning">You have no passkey yet. Whoever knows your password can sign in.</p>}
      <ul>
        {passkeys.data?.map((p) => (
          <li key={p.id}>
            <strong>{p.name}</strong>, added {formatTime(p.createdAt)}
            {p.lastUsedAt && `, last used ${formatTime(p.lastUsedAt)}`}{' '}
            <button
              type="button"
              className="secondary"
              aria-label={`Remove ${p.name}`}
              disabled={busy}
              onClick={() => change(() => api.post<ChangeOutcome>(`/auth/passkeys/${p.id}/remove`))}
            >
              Remove
            </button>
          </li>
        ))}
      </ul>
      {canUsePasskeys() ? (
        <form
          className="card"
          onSubmit={(e) => {
            e.preventDefault()
            change(async () => api.post<ChangeOutcome>('/auth/passkeys', { ...(await createPasskey()), name }))
          }}
        >
          <Field label="Name of the device" error={fieldError(error, 'name')}>
            <input value={name} placeholder="My phone" onChange={(e) => setName(e.target.value)} required maxLength={100} />
          </Field>
          <button disabled={busy}>Add a passkey</button>
        </form>
      ) : (
        <p>This browser cannot use passkeys.</p>
      )}
      <ErrorBox error={error} />
      <OutcomeNotice outcome={outcome} />

      <h2>Display on this device</h2>
      <DisplayForm />

      <h2>Password</h2>
      <NewPasswordForm />

      <h2>Other devices</h2>
      <p>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          onClick={() =>
            void run(async () => {
              await api.post<void>('/auth/end-other-sessions')
              setIsAlone(true)
            })
          }
        >
          Sign out everywhere else
        </button>
      </p>
      {isAlone && (
        <div className="success" role="status">
          Every other session of your account has ended.
        </div>
      )}
      {dialog}
    </>
  )
}
