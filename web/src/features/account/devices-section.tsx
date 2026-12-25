import { useState } from 'react'
import type { Session } from './types'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useLoad } from '../../shared/hooks/use-load'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

const nameOf = (device: string) => {
  const [browser, system] = device.split(' on ')
  return system ? t('{browser} on {system}', { browser, system }) : device === 'Unknown browser' ? t('Unknown browser') : device
}

/** Where the account is signed in. Ending a session needs no confirmation, because it has to be quick. */
export function DevicesSection() {
  const sessions = useLoad<Session[]>('/auth/sessions')
  const { busy, error, run } = useAction()
  const [isAlone, setIsAlone] = useState(false)
  return (
    <>
      <h2>{t('Where you are signed in')}</h2>
      <p className="muted">{t('Do you not know one of these? Sign out there and choose a new password.')}</p>
      <ErrorBox error={sessions.error ?? error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Device')}</th>
              <th>{t('Network address')}</th>
              <th>{t('Signed in')}</th>
              <th>{t('Last used')}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {sessions.data?.map((s) => (
              <tr key={s.id}>
                <td>{nameOf(s.device)}</td>
                <td>{s.address}</td>
                <td>{formatTime(s.createdAt)}</td>
                <td>{s.isCurrent ? t('This device') : formatTime(s.lastUsedAt)}</td>
                <td>
                  {!s.isCurrent && (
                    <button
                      type="button"
                      className="secondary"
                      aria-label={t('Sign out on {device}', { device: nameOf(s.device) })}
                      disabled={busy}
                      onClick={() =>
                        void run(async () => {
                          await api.post<void>(`/auth/sessions/${s.id}/end`)
                          await sessions.reload()
                        })
                      }
                    >
                      {t('Sign out')}
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          onClick={() =>
            void run(async () => {
              await api.post<void>('/auth/end-other-sessions')
              setIsAlone(true)
              await sessions.reload()
            })
          }
        >
          {t('Sign out everywhere else')}
        </button>
      </p>
      {isAlone && (
        <div className="success" role="status">
          {t('Every other session of your account has ended.')}
        </div>
      )}
    </>
  )
}
