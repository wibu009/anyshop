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
            <li>{t('Choose a new password on the page {link}, and remove passkeys and apps that are not yours.', { link: <a href="#/account">{t('My account')}</a> })}</li>
            <li>{t('Look at what each account did on the page {link}. Close those that somebody else used, or reset their sign-in.', { link: <a href="#/staff">{t('Staff')}</a> })}</li>
            <li>{t('Cancel changes further down that you did not ask for, and check the bank account and the address for messages.')}</li>
            <li>{t('Look at the roles, the keys of AIs and the {link}.', { link: <a href="#/audit-log">{t('Audit log')}</a> })}</li>
          </ol>
          <button type="button" disabled={busy} onClick={() => confirm(t('Is everything checked? Refunds, prices and settings then work again.')) && send('/security/resume')}>
            {t('Start everything again')}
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
