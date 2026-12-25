import { useMemo, useState } from 'react'
import { renderSVG } from 'uqr'
import { OutcomeNotice } from './outcome-notice'
import type { ChangeOutcome } from './types'
import { useSensitiveAction } from './use-sensitive-action'
import { useUser } from './user-context'
import { api } from '../../shared/api/client'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

interface Setup {
  key: string
  address: string
}

interface Added {
  waitsUntil: string | null
  recoveryCodes: string[]
}

export function AuthenticatorSection({ onChanged, onShowingCodes }: { onChanged: () => Promise<void>; onShowingCodes?: (isShowing: boolean) => void }) {
  const { authenticator } = useUser()
  const { busy, error, run, dialog } = useSensitiveAction()
  const [setup, setSetup] = useState<Setup>()
  const [added, setAdded] = useState<Added>()
  const [outcome, setOutcome] = useState<ChangeOutcome>()
  const [code, setCode] = useState('')
  const picture = useMemo(() => setup && renderSVG(setup.address, { border: 2 }), [setup])

  return (
    <>
      <h2>{t('Authenticator app')}</h2>
      <p className="muted">
        {t('An app such as Google Authenticator shows a new code every 30 seconds, and you type it after your password. Good for a computer without passkeys. A passkey is safer, because a fake page can ask you for a code too.')}
      </p>
      {added ? (
        <div className="success" role="status">
          <p>
            {added.waitsUntil
              ? t('For the safety of the owner, the app only counts from {waitsUntil}. Until then, sign in as before.', { waitsUntil: formatTime(added.waitsUntil) })
              : t('Done. From now on, signing in with your password also needs a code from the app.')}
          </p>
          <p>{t('These recovery codes open your account if you lose the phone. Each works once. Print them or write them down now, because nobody can show them again.')}</p>
          <ul className="recovery-codes" aria-label={t('Recovery codes')}>
            {added.recoveryCodes.map((c) => (
              <li key={c}>
                <code>{c}</code>
              </li>
            ))}
          </ul>
          <button
            type="button"
            onClick={() => {
              setAdded(undefined)
              onShowingCodes?.(false)
              void onChanged()
            }}
          >
            {t('I saved the codes')}
          </button>
        </div>
      ) : setup ? (
        <form
          className="card"
          onSubmit={(e) => {
            e.preventDefault()
            void run(async () => {
              setAdded(await api.post<Added>('/auth/authenticator', { code }))
              onShowingCodes?.(true)
              setSetup(undefined)
              setCode('')
            })
          }}
        >
          <p>{t('Scan this with the app. If the camera does not work, type the key into the app instead.')}</p>
          <img className="setup-code" src={`data:image/svg+xml,${encodeURIComponent(picture!)}`} alt={t('Code to scan with the authenticator app')} />
          <p>
            <code className="setup-key">{setup.key.match(/.{4}/g)!.join(' ')}</code>
          </p>
          <p>
            <a href={setup.address}>{t('Open the app on this device')}</a>
          </p>
          <Field label={t('The 6 digits that the app shows now')} error={fieldError(error, 'code')}>
            <input value={code} onChange={(e) => setCode(e.target.value)} inputMode="numeric" autoComplete="one-time-code" autoFocus required maxLength={10} />
          </Field>
          <button disabled={busy}>{t('Turn on')}</button>{' '}
          <button type="button" className="secondary" onClick={() => setSetup(undefined)}>
            {t('Cancel')}
          </button>
        </form>
      ) : (
        <>
          {authenticator && (
            <p className={authenticator.recoveryCodesLeft < 3 ? 'warning' : undefined}>
              {t('On since {addedAt}. {left} recovery codes are left. Setting it up again makes new ones.', { addedAt: formatTime(authenticator.addedAt), left: authenticator.recoveryCodesLeft })}
            </p>
          )}
          <p className="actions">
            <button type="button" className={authenticator ? 'secondary' : undefined} disabled={busy} onClick={() => {
              setOutcome(undefined)
              void run(async () => setSetup(await api.post<Setup>('/auth/authenticator/start')))
            }}>
              {authenticator ? t('Set up again') : t('Set up an app')}
            </button>{' '}
            {authenticator && (
              <button type="button" className="secondary" disabled={busy} onClick={() => {
                if (!confirm(t('Turn off the authenticator app? Its codes and the recovery codes stop working.'))) return
                void run(async () => {
                  setOutcome(await api.post<ChangeOutcome>('/auth/authenticator/remove'))
                  await onChanged()
                })
              }}>
                {t('Turn off')}
              </button>
            )}
          </p>
        </>
      )}
      <ErrorBox error={error} />
      <OutcomeNotice outcome={outcome} />
      {dialog}
    </>
  )
}
