import type { ChangeOutcome } from './types'
import { formatTime } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** Says whether a change is in effect or has to wait. */
export function OutcomeNotice({ outcome }: { outcome?: ChangeOutcome }) {
  if (!outcome) return null
  return outcome.waitsUntil ? (
    <div className="warning" role="status">
      {t('This change waits until {waitsUntil}, so you can still stop it if someone else asked for it. The owner got a message. See {link}.', { waitsUntil: formatTime(outcome.waitsUntil), link: <a href="#/security">{t('Security')}</a> })}
    </div>
  ) : (
    <div className="success" role="status">
      {t('Saved. The change is in effect.')}
    </div>
  )
}
