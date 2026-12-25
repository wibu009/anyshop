import { useState } from 'react'
import { EmergencyStop } from '../emergency-stop'
import { OutcomeNotice } from '../outcome-notice'
import { PayoutForm } from '../payout-form'
import type { ChangeOutcome, Security } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import { useUser } from '../user-context'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

export function SecurityPage({ onAccountChanged }: { onAccountChanged: () => Promise<void> }) {
  const user = useUser()
  const { data: security, error: loadError, reload } = useLoad<Security>('/security')
  const { busy, error, run, dialog } = useSensitiveAction()
  const [typedLimit, setLimit] = useState<string>()
  const [email, setEmail] = useState('')
  const [outcome, setOutcome] = useState<ChangeOutcome>()
  if (!security) return <ErrorBox error={loadError} />
  const limit = typedLimit ?? security.dailyRefundLimit ?? ''

  const change = (path: string, body: object) => {
    setOutcome(undefined)
    void run(async () => {
      setOutcome(await api.put<ChangeOutcome>(path, body))
      setLimit(undefined)
      setEmail('')
      await reload()
    })
  }
  const waiting = security.changes.filter((c) => c.status === 'Waiting')

  return (
    <>
      <h1>{t('Security')}</h1>
      <EmergencyStop onChanged={async () => void (await Promise.all([onAccountChanged(), reload()]))} />
      <h2>{t('Settings that a thief would change')}</h2>
      <p className="muted">
        {t('These settings are what a thief would change first. A change needs your passkey, and once the shop has made its first sale, it waits 24 hours from the moment you get the message about it. A link in the message stops the change, even if you cannot sign in any more.')}
      </p>
      {!user.hasPasskey && (
        <p className="warning">
          {t('You need a passkey for these settings. {link}.', { link: <a href="#/account">{t('Add one to your account')}</a> })}
        </p>
      )}
      {!security.canSendMessages && (
        <p className="warning">
          {t('The server has no mail settings, so messages only show up on this page. Before you open the shop, set them up: see “Messages to the owner” in the README.')}
        </p>
      )}
      <ErrorBox error={loadError ?? error} />
      <OutcomeNotice outcome={outcome} />

      {waiting.length > 0 && (
        <>
          <h2>{t('Waiting changes')}</h2>
          {waiting.map((c) => (
            <section className="warning" key={c.id}>
              <p>
                <strong>{say(c.summary)}</strong>
                {t('{br}Asked for by', { br: <br /> })}{' '}<ActorName actor={c.requestedBy} />{t(', {requestedAt}. Takes effect {effectiveAt}.', { requestedAt: formatTime(c.requestedAt), effectiveAt: formatTime(c.effectiveAt) })}
              </p>
              <button
                type="button"
                disabled={busy}
                onClick={() => {
                  if (!confirm(t('Cancel this change? The account that asked for it is signed out everywhere, also if it is yours.'))) return
                  void run(async () => {
                    await api.post<void>(`/security/changes/${c.id}/cancel`)
                    await reload()
                  })
                }}
              >
                {t('Cancel this change')}
              </button>
            </section>
          ))}
        </>
      )}

      <h2>{t('Cash refunds in 24 hours')}</h2>
      <p>
        {t('Now: {part}. Lowering it works at once.', { part: security.dailyRefundLimit ? t('at most {dailyRefundLimit} for the whole shop', { dailyRefundLimit: formatMoney(security.dailyRefundLimit, shopCurrency()) }) : t('no limit') })}
      </p>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          if (!limit && security.dailyRefundLimit && !confirm(t('Remove the limit for refunds?'))) return
          change('/security/daily-refund-limit', { limit: limit || null })
        }}
      >
        <Field label={t('New limit (empty for no limit)')} error={fieldError(error, 'limit')}>
          <MoneyInput value={limit} onChange={setLimit} />
        </Field>
        <button disabled={busy || !user.hasPasskey}>{t('Change limit')}</button>
      </form>

      <h2>{t('Where messages go')}</h2>
      <p>
        {t('Now: {notificationEmail}. The old address hears about a new one. Best is an address that is not the one you sign in with.', { notificationEmail: security.notificationEmail })}
      </p>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          change('/security/notification-email', { email })
        }}
      >
        <Field label={t('New address')} error={fieldError(error, 'email')}>
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required maxLength={254} />
        </Field>
        <button disabled={busy || !user.hasPasskey}>{t('Change address')}</button>
      </form>

      <h2>{t('Where customers send their money')}</h2>
      <p>
        {t('Now:')}{' '}
        {security.payoutAccount
          ? t('{accountNumber} at {bankName} ({holder})', { accountNumber: security.payoutAccount.accountNumber, bankName: security.payoutAccount.bankName, holder: security.payoutAccount.holder })
          : t('nowhere. The web shop does not offer bank transfers.')}
      </p>
      <PayoutForm
        key={JSON.stringify(security.payoutAccount)}
        account={security.payoutAccount}
        busy={busy || !user.hasPasskey}
        error={error}
        onSave={(account) => change('/security/payout-account', account)}
      />

      <p>
        <a href={`#/staff/${user.id}`}>{t('What your own account did')}</a>
      </p>

      <h2>{t('Copy of the audit log')}</h2>
      {security.auditCopy ? (
        <p className={security.auditCopy.failingSince ? 'warning' : undefined}>
          {security.auditCopy.failingSince
            ? t('{host} has not taken new entries since {failingSince}. They go out when it works again.', { host: security.auditCopy.host, failingSince: formatTime(security.auditCopy.failingSince) })
            : security.auditCopy.sentAt
              ? t('{host} keeps a copy. The last entries went there {sentAt}.', { host: security.auditCopy.host, sentAt: formatTime(security.auditCopy.sentAt) })
              : t('{host} gets a copy from now on.', { host: security.auditCopy.host })}
        </p>
      ) : (
        <p className="muted">{t('The audit log is only in this shop. Whoever breaks into the server could change it. The person who runs the server can send a copy somewhere else: see “A copy of the audit log” in docs/OPERATIONS.md.')}</p>
      )}

      <h2>{t('Messages')}</h2>
      {security.messages.length === 0 && <p>{t('There are none.')}</p>}
      <ul>
        {security.messages.map((m) => (
          <li key={m.id}>
            <strong>{say(m.subject)}</strong>, {formatTime(m.createdAt)}
            <span className="muted"> {m.sentAt ? t('(sent)') : t('(not sent yet)')}</span>
            <div className="lines">{m.body.split('\n').map((line) => say(line)).join('\n')}</div>
          </li>
        ))}
      </ul>
      {dialog}
    </>
  )
}
