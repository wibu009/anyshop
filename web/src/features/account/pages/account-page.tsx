import { AuthenticatorSection } from '../authenticator-section'
import { DevicesSection } from '../devices-section'
import { NewPasswordForm } from '../new-password-form'
import { PasskeySection } from '../passkey-section'
import { useUser } from '../user-context'
import { DisplayForm } from '../../../admin/display-form'
import { t } from '../../../shared/i18n/t'

export function AccountPage({ onChanged }: { onChanged: () => Promise<void> }) {
  const user = useUser()
  return (
    <>
      <h1>{t('My account')}</h1>
      <dl>
        <dt>{t('Email')}</dt>
        <dd>{user.email}</dd>
        <dt>{t('Name')}</dt>
        <dd>{user.name}</dd>
        <dt>{t('Role')}</dt>
        <dd>{user.isOwner ? t('Owner') : user.role}</dd>
      </dl>
      {!user.hasPasskey && !user.authenticator && (
        <p className="warning">{t('You sign in with only a password, so whoever knows it can sign in too. Add a passkey or an authenticator app.')}</p>
      )}

      <PasskeySection onChanged={onChanged} />
      <AuthenticatorSection onChanged={onChanged} />

      <h2>{t('Password')}</h2>
      <NewPasswordForm />

      <DevicesSection />

      <h2>{t('Display on this device')}</h2>
      <DisplayForm />
    </>
  )
}
