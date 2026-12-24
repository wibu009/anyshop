import { useState } from 'react'
import type { Actor, Decimal } from '../../../shared/api/types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'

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
  status: 'Open' | 'Accepted' | 'Dismissed'
  createdAt: string
  actor: Actor
  decidedAt: string | null
  decidedBy: Actor | null
}

/** What an AI worker suggests to order again. A person decides, and orders at the supplier. */
export function ReorderPage() {
  const { data, error: loadError, reload } = useLoad<Suggestion[]>('/reorder-suggestions')
  const { busy, error, run } = useAction()
  const [isCopied, setIsCopied] = useState(false)
  const decide = (id: string, what: 'accept' | 'dismiss') =>
    void run(async () => {
      try {
        await api.post<void>(`/reorder-suggestions/${id}/${what}`)
      } finally {
        await reload()
      }
    })
  const open = data?.filter((s) => s.status === 'Open') ?? []
  const accepted = data?.filter((s) => s.status === 'Accepted') ?? []
  const row = (s: Suggestion) => (
    <>
      <td>
        {s.name}
        <div className="muted">
          {s.sku}, {s.location}
        </div>
      </td>
      <td className="number">
        {formatNumber(s.onHand)}
        {s.reserved !== '0' && <div className="muted">{formatNumber(s.reserved)} reserved</div>}
      </td>
      <td className="number">
        <strong>{formatNumber(s.quantity)}</strong>
      </td>
    </>
  )
  return (
    <>
      <h1>What to reorder</h1>
      <p className="muted">
        An AI worker looks at what was sold and what is left. You decide. Ordering at the supplier is up to you, and the goods count once you receive them.
        The owner sets up the worker on the page “AI workers”.
      </p>
      <ErrorBox error={loadError ?? error} />
      {data && open.length === 0 && <p>There is nothing to decide.</p>}
      {open.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Product</th>
                <th className="number">In stock now</th>
                <th className="number">Order</th>
                <th>Why</th>
                <th>Suggested by</th>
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
                    <button type="button" disabled={busy} aria-label={`Accept ${s.name}`} onClick={() => decide(s.id, 'accept')}>
                      Accept
                    </button>{' '}
                    <button type="button" className="secondary" disabled={busy} aria-label={`Dismiss ${s.name}`} onClick={() => decide(s.id, 'dismiss')}>
                      Dismiss
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {accepted.length > 0 && (
        <>
          <h2>Accepted in the last 4 weeks</h2>
          <p>
            <button
              type="button"
              className="secondary"
              onClick={() =>
                void navigator.clipboard
                  .writeText(accepted.map((s) => `${formatNumber(s.quantity)} × ${s.name} (${s.sku})`).join('\n'))
                  .then(() => setIsCopied(true), () => setIsCopied(false))
              }
            >
              {isCopied ? 'Copied' : 'Copy as a list for the supplier'}
            </button>
          </p>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Product</th>
                  <th className="number">In stock now</th>
                  <th className="number">Order</th>
                  <th>Accepted by</th>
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
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  )
}
