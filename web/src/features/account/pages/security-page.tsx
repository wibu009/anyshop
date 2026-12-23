import { useState } from 'react'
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

export function SecurityPage() {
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
      <h1>Security</h1>
      <p className="muted">
        These settings are what a thief would change first. A change needs your passkey, and once the shop has made its first sale,
        it waits 24 hours from the moment you get the message about it. A link in the message stops the change, even if you
        cannot sign in any more.
      </p>
      {!user.hasPasskey && (
        <p className="warning">
          You need a passkey for these settings. <a href="#/account">Add one to your account</a>.
        </p>
      )}
      {!security.canSendMessages && (
        <p className="warning">
          The server has no mail settings, so messages only show up on this page. Before you open the shop, set them up: see
          “Messages to the owner” in the README.
        </p>
      )}
      <ErrorBox error={loadError ?? error} />
      <OutcomeNotice outcome={outcome} />

      {waiting.length > 0 && (
        <>
          <h2>Waiting changes</h2>
          {waiting.map((c) => (
            <section className="warning" key={c.id}>
              <p>
                <strong>{c.summary}</strong>
                <br />
                Asked for by <ActorName actor={c.requestedBy} />, {formatTime(c.requestedAt)}. Takes effect {formatTime(c.effectiveAt)}.
              </p>
              <button
                type="button"
                disabled={busy}
                onClick={() => {
                  if (!confirm('Cancel this change? The account that asked for it is signed out everywhere, also if it is yours.')) return
                  void run(async () => {
                    await api.post<void>(`/security/changes/${c.id}/cancel`)
                    await reload()
                  })
                }}
              >
                Cancel this change
              </button>
            </section>
          ))}
        </>
      )}

      <h2>Cash refunds in 24 hours</h2>
      <p>
        Now:{' '}
        {security.dailyRefundLimit ? `at most ${formatMoney(security.dailyRefundLimit, shopCurrency())} for the whole shop` : 'no limit'}.
        Lowering it works at once.
      </p>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          if (!limit && security.dailyRefundLimit && !confirm('Remove the limit for refunds?')) return
          change('/security/daily-refund-limit', { limit: limit || null })
        }}
      >
        <Field label="New limit (empty for no limit)" error={fieldError(error, 'limit')}>
          <MoneyInput value={limit} onChange={setLimit} />
        </Field>
        <button disabled={busy || !user.hasPasskey}>Change limit</button>
      </form>

      <h2>Where messages go</h2>
      <p>
        Now: {security.notificationEmail}. The old address hears about a new one. Best is an address that is not the one you sign
        in with.
      </p>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          change('/security/notification-email', { email })
        }}
      >
        <Field label="New address" error={fieldError(error, 'email')}>
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required maxLength={254} />
        </Field>
        <button disabled={busy || !user.hasPasskey}>Change address</button>
      </form>

      <h2>Where customers send their money</h2>
      <p>
        Now:{' '}
        {security.payoutAccount
          ? `${security.payoutAccount.accountNumber} at ${security.payoutAccount.bankName} (${security.payoutAccount.holder})`
          : 'nowhere. The web shop does not offer bank transfers.'}
      </p>
      <PayoutForm
        key={JSON.stringify(security.payoutAccount)}
        account={security.payoutAccount}
        busy={busy || !user.hasPasskey}
        error={error}
        onSave={(account) => change('/security/payout-account', account)}
      />

      <h2>Messages</h2>
      {security.messages.length === 0 && <p>There are none.</p>}
      <ul>
        {security.messages.map((m) => (
          <li key={m.id}>
            <strong>{m.subject}</strong>, {formatTime(m.createdAt)}
            <span className="muted"> {m.sentAt ? '(sent)' : '(not sent yet)'}</span>
            <div className="lines">{m.body}</div>
          </li>
        ))}
      </ul>
      {dialog}
    </>
  )
}
