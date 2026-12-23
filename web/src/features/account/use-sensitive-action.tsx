import { useState, type ReactNode } from 'react'
import { confirmWithPasskey } from './passkeys'
import { useUser } from './user-context'
import { api, ApiError } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'

/**
 * Runs a change that the server only accepts right after the person proved who they are. If the server asks for that,
 * the dialog appears, and afterwards the same change runs again.
 */
export function useSensitiveAction(): {
  busy: boolean
  error: unknown
  run: (work: () => Promise<void>) => Promise<void>
  dialog: ReactNode
} {
  const { busy, error, run: start, setError } = useAction()
  const [waiting, setWaiting] = useState<() => Promise<void>>()

  const run = (work: () => Promise<void>) =>
    start(async () => {
      try {
        await work()
      } catch (e) {
        if (!(e instanceof ApiError && e.code === 'confirmation_needed')) throw e
        setWaiting(() => work)
      }
    })

  const dialog = waiting && (
    <ConfirmDialog
      onCancel={() => setWaiting(undefined)}
      onConfirmed={() => {
        setWaiting(undefined)
        setError(undefined)
        void start(waiting)
      }}
    />
  )
  return { busy, error, run, dialog }
}

function ConfirmDialog({ onConfirmed, onCancel }: { onConfirmed: () => void; onCancel: () => void }) {
  const user = useUser()
  const [password, setPassword] = useState('')
  const { busy, error, run } = useAction()
  const confirm = () =>
    void run(async () => {
      if (user.hasPasskey) await confirmWithPasskey()
      else await api.post<void>('/auth/confirm', { password })
      onConfirmed()
    })
  return (
    <div className="overlay">
      <form
        className="card"
        role="dialog"
        aria-modal="true"
        aria-label="Confirm that it is you"
        onSubmit={(e) => {
          // The dialog can sit inside another form.
          e.preventDefault()
          e.stopPropagation()
          confirm()
        }}
      >
        <h2>Confirm that it is you</h2>
        <p>This change is sensitive, so an open session is not enough for it.</p>
        {!user.hasPasskey && (
          <Field label="Your password">
            <input
              type="password"
              autoComplete="current-password"
              autoFocus
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </Field>
        )}
        <button disabled={busy}>{user.hasPasskey ? 'Use my passkey' : 'Confirm'}</button>{' '}
        <button type="button" className="secondary" onClick={onCancel}>
          Cancel
        </button>
        <ErrorBox error={error} />
      </form>
    </div>
  )
}
