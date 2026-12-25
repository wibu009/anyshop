import { useSensitiveAction } from './use-sensitive-action'
import { useUser } from './user-context'
import { api } from '../../shared/api/client'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

/** The first thing to do if somebody may have broken in. Stopping asks for nothing, and starting again asks for a proof. */
export function EmergencyStop({ onChanged }: { onChanged: () => Promise<void> }) {
  const user = useUser()
  const { busy, error, run, dialog } = useSensitiveAction()
  const send = (path: string) =>
    void run(async () => {
      await api.post<void>(path)
      await onChanged()
    })
  return (
    <section className={user.stoppedAt ? 'warning' : 'card'} aria-label={t('Emergency')}>
      {user.stoppedAt ? (
        <>
          <h2>{t('The shop is stopped since {stoppedAt}', { stoppedAt: formatTime(user.stoppedAt) })}</h2>
          <p>{t('Everybody was signed out. Refunds, prices, settings and new accounts wait, and no AI gets in. Selling goes on. Do this now:')}</p>
          <ol>
            <li>{t('Cancel changes further down that you did not ask for, and look at the bank account and the address for messages.')}</li>
            <li>{t('Remove passkeys and apps that are not yours on the page {link}, and choose a new password.', { link: <a href="#/account">{t('My account')}</a> })}</li>
            <li>{t('Look at what each account did on the page {link}. Close those that somebody else used, or reset their sign-in.', { link: <a href="#/staff">{t('Staff')}</a> })}</li>
            <li>{t('Look at the roles, the keys of AIs and the {link}.', { link: <a href="#/audit-log">{t('Audit log')}</a> })}</li>
            <li>{t('Did somebody change prices or rules? You can put a price right now, and bring back an older version on the page {link}.', { link: <a href="#/configuration">{t('Configuration')}</a> })}</li>
          </ol>
          {!user.hasPasskey && !user.authenticator && (
            <p>
              <strong>{t('Your account has only a password, so a thief who knows it can start everything again. The person who runs the server can give you a new one at once: see “The owner cannot sign in any more” in docs/OPERATIONS.md.')}</strong>
            </p>
          )}
          <button type="button" disabled={busy} onClick={() => confirm(t('Is everything checked? Refunds, prices and settings then work again.')) && send('/security/resume')}>
            {t('Start everything again')}
          </button>{' '}
          <button type="button" className="secondary" disabled={busy} onClick={() => send('/security/stop')}>
            {t('Sign everybody out once more')}
          </button>
        </>
      ) : (
        <>
          <h2>{t('Did somebody break in?')}</h2>
          <p>{t('This signs everybody out except you. Refunds, prices, settings and new accounts wait, and no AI gets in. Your staff can sign in again and go on selling.')}</p>
          <button type="button" className="danger" disabled={busy} onClick={() => confirm(t('Stop the shop now? Everybody else is signed out, also at the counter.')) && send('/security/stop')}>
            {t('Stop everything now')}
          </button>
        </>
      )}
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}
