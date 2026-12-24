import { useState } from 'react'
import type { ReceivedSale, Till } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

const states = { Waiting: ['Waits for you', 'wait'], Allowed: ['Allowed', 'good'], Blocked: ['Blocked', undefined] } as const

/** Which browsers may sell without a connection. Only the owner decides. */
function Tills() {
  const { data, error: loadError, reload } = useLoad<Till[]>('/offline-tills')
  const { busy, error, run, dialog } = useSensitiveAction()
  const decide = (id: string, what: 'allow' | 'block') =>
    void run(async () => {
      await api.post<void>(`/offline-tills/${id}/${what}`)
      await reload()
    })
  return (
    <section>
      <h2>Tills</h2>
      <p className="muted">
        What an allowed till sends goes into the books with the prices it used. Allow only computers of the shop, and block one that is lost. People ask for it
        on the page “Till without a connection”.
      </p>
      <ErrorBox error={loadError ?? error} />
      {dialog}
      {data?.length === 0 && <p>Nobody has asked for one.</p>}
      <div className="columns">
        {data?.map((till) => {
          const [text, tone] = states[till.status]
          return (
            <section className="card" key={till.id} aria-label={till.name}>
              <h3>{till.name}</h3>
              <p>
                <span className="state" data-tone={tone}>
                  {text}
                </span>
              </p>
              <dl>
                <dt>Order numbers</dt>
                <dd>{till.prefix}…</dd>
                <dt>Asked for by</dt>
                <dd>
                  <ActorName actor={till.requestedBy} />, {formatTime(till.requestedAt)}
                </dd>
                <dt>Last sale sent</dt>
                <dd>{till.lastSaleAt ? formatTime(till.lastSaleAt) : 'Never'}</dd>
              </dl>
              {till.status === 'Waiting' && (
                <button type="button" disabled={busy} aria-label={`Allow ${till.name}`} onClick={() => decide(till.id, 'allow')}>
                  Allow
                </button>
              )}{' '}
              {till.status !== 'Blocked' && (
                <button
                  type="button"
                  className="secondary"
                  disabled={busy}
                  aria-label={`Block ${till.name}`}
                  onClick={() => confirm(`Block ${till.name} for good?`) && decide(till.id, 'block')}
                >
                  Block
                </button>
              )}
            </section>
          )
        })}
      </div>
    </section>
  )
}

function SaleCard({ sale, onChanged }: { sale: ReceivedSale; onChanged: () => Promise<void> }) {
  const { busy, error, run } = useAction()
  const [note, setNote] = useState('')
  const review = (isReal: boolean) =>
    void run(async () => {
      await api.post<void>(`/offline-sales/${sale.id}/review`, { isReal, note: note || null })
      await onChanged()
    })
  return (
    <section className="card" aria-label={`Sale ${sale.number}`}>
      <h3>
        {sale.isInTheBooks ? <a href={`#/orders/${sale.id}`}>{sale.number}</a> : sale.number}, {formatMoney(sale.total)}
      </h3>
      <p>
        <ActorName actor={sale.soldBy} /> at {sale.till}, {formatTime(sale.soldAt)}
      </p>
      <ul>
        {sale.lines.map((line, i) => (
          <li key={i}>
            {formatNumber(line.quantity)} × {line.name}
            {line.serial && `, S/N ${line.serial}`}, {formatMoney(line.unitPrice)}
          </li>
        ))}
      </ul>
      {sale.problems.length > 0 && (
        <ul className="warning" aria-label="Problems">
          {sale.problems.map((problem, i) => (
            <li key={i}>{problem}</li>
          ))}
        </ul>
      )}
      <p className="muted">{sale.isInTheBooks ? 'It is in the books. Correct what is needed, for example count the goods.' : 'It is not in the books yet: no order, no money and no change of the stock.'}</p>
      <Field label={sale.isInTheBooks ? 'Note (optional)' : 'Note, needed if it did not happen'} error={fieldError(error, 'note')}>
        <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={300} />
      </Field>
      <button type="button" disabled={busy} onClick={() => review(true)}>
        {sale.isInTheBooks ? 'Done' : 'It is real, record it'}
      </button>{' '}
      {!sale.isInTheBooks && (
        <button type="button" className="secondary" disabled={busy} onClick={() => review(false)}>
          It did not happen
        </button>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

function Reviews() {
  const { data, error, reload } = useLoad<ReceivedSale[]>('/offline-sales?open=true')
  return (
    <section>
      <h2>To look at</h2>
      <p className="muted">These sales happened without a connection, and something about them does not fit.</p>
      <ErrorBox error={error} />
      {data?.length === 0 && <p>There is nothing to look at.</p>}
      <div className="columns">
        {data?.map((sale) => (
          <SaleCard key={sale.id} sale={sale} onChanged={reload} />
        ))}
      </div>
    </section>
  )
}

export function OfflineSalesPage() {
  const user = useUser()
  return (
    <>
      <h1>Offline sales</h1>
      {can(user, 'ReviewOfflineSales') && user.type === 'Human' && <Reviews />}
      {user.isOwner && user.type === 'Human' && <Tills />}
    </>
  )
}
