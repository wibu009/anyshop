import { useState } from 'react'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

/**
 * The link in a message to the owner leads here. It works without signing in. It asks first, because mail programs
 * open links to check them.
 */
export function CancelChangePage({ token }: { token: string }) {
  const { busy, error, run } = useAction()
  const [isDone, setIsDone] = useState(false)
  return (
    <main className="alone">
      <h1>{t('Cancel a security change')}</h1>
      {isDone ? (
        <div className="success" role="status">
          <p>{t('The change is cancelled, and the account that asked for it was signed out everywhere.')}</p>
          <p>
            {t('Someone could use that account. {link}, choose a new password and remove passkeys that are not yours.', { link: <a href="#/account">{t('Sign in')}</a> })}
          </p>
        </div>
      ) : (
        <div className="card">
          <p>{t('If you did not ask for the change in the message, cancel it now. Nothing else in the shop changes.')}</p>
          <button
            type="button"
            disabled={busy}
            onClick={() =>
              void run(async () => {
                await api.post<void>('/security/cancel-by-link', { token })
                setIsDone(true)
              })
            }
          >
            {t('Cancel the change')}
          </button>
          <ErrorBox error={error} />
        </div>
      )}
    </main>
  )
}
