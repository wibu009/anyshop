import { useEffect, useRef, useState, type ReactNode } from 'react'
import { confirmWithPasskey } from './passkeys'
import { useUser } from './user-context'
import { api, ApiError } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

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
  const [code, setCode] = useState('')
  const { busy, error, run } = useAction()
  // A native dialog keeps the keyboard inside and closes with Escape.
  const dialog = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    if (!dialog.current?.open) dialog.current?.showModal()
  }, [])
  const confirm = () =>
    void run(async () => {
      if (user.hasPasskey) await confirmWithPasskey()
      else await api.post<void>('/auth/confirm', { password, code: code || null })
      onConfirmed()
    })
  return (
    <dialog ref={dialog} aria-label={t('Confirm that it is you')} onClose={onCancel}>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          confirm()
        }}
      >
        <h2>{t('Confirm that it is you')}</h2>
        <p>{t('This change is sensitive, so an open session is not enough for it.')}</p>
        {!user.hasPasskey && (
          <Field label={t('Your password')}>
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
        {!user.hasPasskey && (user.authenticator || (error instanceof ApiError && error.code === 'code_needed') || code) && (
          <Field label={t('Code from your authenticator app')} error={fieldError(error, 'code')}>
            <input value={code} onChange={(e) => setCode(e.target.value)} autoComplete="one-time-code" required maxLength={30} />
            <small className="muted">{t('No phone? Type one of your recovery codes.')}</small>
          </Field>
        )}
        <button disabled={busy} autoFocus={user.hasPasskey}>
          {user.hasPasskey ? t('Use my passkey') : t('Confirm')}
        </button>{' '}
        <button type="button" className="secondary" onClick={onCancel}>
          {t('Cancel')}
        </button>
        <ErrorBox error={error} />
      </form>
    </dialog>
  )
}
