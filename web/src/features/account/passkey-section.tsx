import { useState } from 'react'
import { OutcomeNotice } from './outcome-notice'
import { canUsePasskeys, createPasskey } from './passkeys'
import type { ChangeOutcome, Passkey } from './types'
import { useSensitiveAction } from './use-sensitive-action'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export function PasskeySection({ onChanged }: { onChanged: () => Promise<void> }) {
  const passkeys = useLoad<Passkey[]>('/auth/passkeys')
  const { busy, error, run, dialog } = useSensitiveAction()
  const [name, setName] = useState('')
  const [outcome, setOutcome] = useState<ChangeOutcome>()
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
      <h2>{t('Passkeys')}</h2>
      <p className="muted">
        {t('A passkey signs you in with your fingerprint, your face or the code of your device. It cannot be guessed, and it does not work on a fake page. Add a second device, so that losing one does not lock you out.')}
      </p>
      <ErrorBox error={passkeys.error} />
      <ul>
        {passkeys.data?.map((p) => (
          <li key={p.id}>
            {t('{strong}, added {createdAt}{lastUsedAt}', { strong: <strong>{p.name}</strong>, createdAt: formatTime(p.createdAt), lastUsedAt: p.lastUsedAt && t(', last used {lastUsedAt}', { lastUsedAt: formatTime(p.lastUsedAt) }) })}{' '}
            <button
              type="button"
              className="secondary"
              aria-label={t('Remove {name}', { name: p.name })}
              disabled={busy}
              onClick={() => change(() => api.post<ChangeOutcome>(`/auth/passkeys/${p.id}/remove`))}
            >
              {t('Remove')}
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
          <Field label={t('Name of the device')} error={fieldError(error, 'name')}>
            <input value={name} placeholder={t('My phone')} onChange={(e) => setName(e.target.value)} required maxLength={100} />
          </Field>
          <button disabled={busy}>{t('Add a passkey')}</button>
        </form>
      ) : (
        <p>{t('This browser cannot use passkeys.')}</p>
      )}
      <ErrorBox error={error} />
      <OutcomeNotice outcome={outcome} />
      {dialog}
    </>
  )
}
