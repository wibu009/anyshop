import { useState } from 'react'
import { OutcomeNotice } from './outcome-notice'
import type { ChangeOutcome } from './types'
import { useSensitiveAction } from './use-sensitive-action'
import { api } from '../../shared/api/client'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export function NewPasswordForm({ onChanged }: { onChanged?: () => void }) {
  const [password, setPassword] = useState('')
  const [outcome, setOutcome] = useState<ChangeOutcome>()
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          setOutcome(undefined)
          void run(async () => {
            setOutcome(await api.put<ChangeOutcome>('/auth/password', { password }))
            setPassword('')
            onChanged?.()
          })
        }}
      >
        <Field label={t('New password, at least 10 characters')} error={fieldError(error, 'password')}>
          <input
            type="password"
            autoComplete="new-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
            minLength={10}
          />
        </Field>
        <button disabled={busy}>{t('Change password')}</button>
        <ErrorBox error={error} />
      </form>
      <OutcomeNotice outcome={outcome} />
      {dialog}
    </>
  )
}
