import { useState } from 'react'
import { canUsePasskeys, signInWithPasskey } from '../passkeys'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

export function SignInPage({ onSignedIn }: { onSignedIn: () => Promise<void> }) {
  const { busy, error, run } = useAction()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  return (
    <main className="alone">
      <h1>{t('Sign in to AnyShop')}</h1>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>('/auth/sign-in', { email, password })
            await onSignedIn()
          })
        }}
      >
        <Field label={t('Email')}>
          <input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} required />
        </Field>
        <Field label={t('Password')}>
          <input
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </Field>
        <button disabled={busy}>{t('Sign in')}</button>
        {canUsePasskeys() && (
          <p>
            <button
              type="button"
              className="secondary"
              disabled={busy}
              onClick={() =>
                void run(async () => {
                  await signInWithPasskey()
                  await onSignedIn()
                })
              }
            >
              {t('Use a passkey')}
            </button>
          </p>
        )}
        <ErrorBox error={error} />
      </form>
    </main>
  )
}
