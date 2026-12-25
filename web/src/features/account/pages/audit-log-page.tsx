import { AuditEntries } from '../audit-entries'
import { t } from '../../../shared/i18n/t'

export function AuditLogPage() {
  return (
    <>
      <h1>{t('Audit log')}</h1>
      <p className="muted">
        {t('Sign-ins, prices, configuration and AI assistants, newest first. Entries are never edited or deleted. Orders, payments and stock movements show who acted on their own pages.')}
      </p>
      <AuditEntries />
    </>
  )
}
