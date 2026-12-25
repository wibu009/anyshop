import { formatQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import type { Actor, Decimal } from '../../../shared/api/types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

interface Suggestion {
  id: string
  name: string
  sku: string
  location: string
  onHand: Decimal
  reserved: Decimal
  quantity: Decimal
  /** Written by an AI. Text, nothing more. */
  reason: string
  status: 'Open' | 'Accepted' | 'Ordered' | 'Dismissed'
  createdAt: string
  actor: Actor
  decidedAt: string | null
  decidedBy: Actor | null
  orderedAt: string | null
}

/** What an AI employee suggests to order again. A person decides, and orders at the supplier. */
export function ReorderPage() {
  const { data, error: loadError, reload } = useLoad<{ suggestions: Suggestion[]; moreOpen: number }>('/reorder-suggestions')
  const { busy, error, run } = useAction()
  const [copied, setCopied] = useState<string>()
  const [copyFailed, setCopyFailed] = useState(false)
  const send = (path: string, body?: object) =>
    void run(async () => {
      try {
        await api.post<void>(path, body)
      } finally {
        await reload()
      }
    })
  const decide = (id: string, what: 'accept' | 'dismiss') => send(`/reorder-suggestions/${id}/${what}`)
  const having = (status: Suggestion['status']) => data?.suggestions.filter((s) => s.status === status) ?? []
  const [open, accepted, ordered] = [having('Open'), having('Accepted'), having('Ordered')]
  const locations = [...new Set(accepted.map((s) => s.location))]
  // One block for each location, because the supplier has to know where to bring it.
  const list = locations
    .map((location) =>
      [`${location}:`, ...accepted.filter((s) => s.location === location).map((s) => `${formatQuantity(s.quantity)} × ${s.name} (${s.sku})`)].join('\n'),
    )
    .join('\n\n')
  const row = (s: Suggestion) => (
    <>
      <td>
        {s.name}
        <div className="muted">
          {s.sku}, {s.location}
        </div>
      </td>
      <td className="number">
        {formatQuantity(s.onHand)}
        {s.reserved !== '0' && <div className="muted">{t('{reserved} reserved', { reserved: formatNumber(s.reserved) })}</div>}
      </td>
      <td className="number">
        <strong>{formatQuantity(s.quantity)}</strong>
      </td>
    </>
  )
  return (
    <>
      <h1>{t('What to reorder')}</h1>
      <p className="muted">
        {t('An AI looks at what was sold and what is left. You decide. Ordering at the supplier is up to you, and the goods count once you receive them. The owner adds it on the page “AI”.')}
      </p>
      <ErrorBox error={loadError ?? error} />
      {data && open.length === 0 && <p>{t('There is nothing to decide.')}</p>}
      {open.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Product')}</th>
                <th className="number">{t('In stock now')}</th>
                <th className="number">{t('To order')}</th>
                <th>{t('Why')}</th>
                <th>{t('Suggested by')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {open.map((s) => (
                <tr key={s.id}>
                  {row(s)}
                  <td>{s.reason}</td>
                  <td>
                    <ActorName actor={s.actor} />
                    <div className="muted">{formatTime(s.createdAt)}</div>
                  </td>
                  <td>
                    <button type="button" disabled={busy} aria-label={t('Accept {name}', { name: s.name })} onClick={() => decide(s.id, 'accept')}>
                      {t('Accept')}
                    </button>{' '}
                    <button type="button" className="secondary" disabled={busy} aria-label={t('Dismiss {name}', { name: s.name })} onClick={() => decide(s.id, 'dismiss')}>
                      {t('Dismiss')}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data !== undefined && data.moreOpen > 0 && <p className="muted">{t('{moreOpen} more will show up once you have decided about these.', { moreOpen: data.moreOpen })}</p>}
      {accepted.length > 0 && (
        <>
          <h2>{t('To order')}</h2>
          <p className="muted">{t('Mark the goods once you have ordered them. The worker then knows that they are on their way.')}</p>
          <p>
            <button type="button" className="secondary" onClick={() => void navigator.clipboard.writeText(list).then(() => (setCopied(list), setCopyFailed(false)), () => setCopyFailed(true))}>
              {copied === list ? t('Copied') : t('Copy as a list for the supplier')}
            </button>{' '}
            <button type="button" disabled={busy} onClick={() => send('/reorder-suggestions/ordered', { ids: accepted.map((s) => s.id) })}>
              {t('All of these are ordered')}
            </button>
          </p>
          {copyFailed && <textarea aria-label={t('List for the supplier')} readOnly rows={8} value={list} />}
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Product')}</th>
                  <th className="number">{t('In stock now')}</th>
                  <th className="number">{t('To order')}</th>
                  <th>{t('Accepted by')}</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {accepted.map((s) => (
                  <tr key={s.id}>
                    {row(s)}
                    <td>
                      {s.decidedBy && <ActorName actor={s.decidedBy} />}
                      <div className="muted">{s.decidedAt && formatTime(s.decidedAt)}</div>
                    </td>
                    <td>
                      <button type="button" className="secondary" disabled={busy} aria-label={t('{name} is ordered', { name: s.name })} onClick={() => send('/reorder-suggestions/ordered', { ids: [s.id] })}>
                        {t('Ordered')}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
      {ordered.length > 0 && (
        <details>
          <summary>{t('Ordered in the last 4 weeks')}</summary>
          <ul>
            {ordered.map((s) => (
              <li key={s.id}>
                {formatQuantity(s.quantity)} × {s.name} ({s.sku}), {s.location}, {s.orderedAt && formatTime(s.orderedAt)}
              </li>
            ))}
          </ul>
        </details>
      )}
    </>
  )
}
