import { formatQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import type { ReceivedSale, Till } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const states = { Waiting: [t('Waits for you'), 'wait'], Allowed: [t('Allowed'), 'good'], Blocked: [t('Blocked'), undefined] } as const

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
      <h2>{t('Tills')}</h2>
      <p className="muted">
        {t('What an allowed till sends goes into the books with the prices it used. Allow only computers of the shop, and block one that is lost. People ask for it on the page “Till without a connection”.')}
      </p>
      <ErrorBox error={loadError ?? error} />
      {dialog}
      {data?.length === 0 && <p>{t('Nobody has asked for one.')}</p>}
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
                <dt>{t('Order numbers')}</dt>
                <dd>{till.prefix}…</dd>
                <dt>{t('Asked for by')}</dt>
                <dd>
                  <ActorName actor={till.requestedBy} />, {formatTime(till.requestedAt)}
                </dd>
                <dt>{t('Last sale sent')}</dt>
                <dd>{till.lastSaleAt ? formatTime(till.lastSaleAt) : t('Never')}</dd>
              </dl>
              {till.status === 'Waiting' && (
                <button type="button" disabled={busy} aria-label={t('Allow {name}', { name: till.name })} onClick={() => decide(till.id, 'allow')}>
                  {t('Allow')}
                </button>
              )}{' '}
              {till.status !== 'Blocked' && (
                <button
                  type="button"
                  className="secondary"
                  disabled={busy}
                  aria-label={t('Block {name}', { name: till.name })}
                  onClick={() => confirm(t('Block {name} for good?', { name: till.name })) && decide(till.id, 'block')}
                >
                  {t('Block')}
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
    <section className="card" aria-label={t('Sale {number}', { number: sale.number })}>
      <h3>
        {sale.isInTheBooks ? <a href={`#/orders/${sale.id}`}>{sale.number}</a> : sale.number}, {formatMoney(sale.total)}
      </h3>
      <p>
        <ActorName actor={sale.soldBy} />{' '}{t('at {till}, {soldAt}', { till: sale.till, soldAt: formatTime(sale.soldAt) })}
      </p>
      <ul>
        {sale.lines.map((line, i) => (
          <li key={i}>
            {formatQuantity(line.quantity)} × {line.name}
            {line.serial && `, S/N ${line.serial}`}, {formatMoney(line.unitPrice)}
          </li>
        ))}
      </ul>
      {sale.problems.length > 0 && (
        <ul className="warning" aria-label={t('Problems')}>
          {sale.problems.map((problem, i) => (
            <li key={i}>{say(problem)}</li>
          ))}
        </ul>
      )}
      <p className="muted">{sale.isInTheBooks ? t('It is in the books. Correct what is needed, for example count the goods.') : t('It is not in the books yet: no order, no money and no change of the stock.')}</p>
      <Field label={sale.isInTheBooks ? t('Note (optional)') : t('Note, needed if it did not happen')} error={fieldError(error, 'note')}>
        <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={300} />
      </Field>
      <button type="button" disabled={busy} onClick={() => review(true)}>
        {sale.isInTheBooks ? t('Done') : t('It is real, record it')}
      </button>{' '}
      {!sale.isInTheBooks && (
        <button type="button" className="secondary" disabled={busy} onClick={() => review(false)}>
          {t('It did not happen')}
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
      <h2>{t('To look at')}</h2>
      <p className="muted">{t('These sales happened without a connection, and something about them does not fit.')}</p>
      <ErrorBox error={error} />
      {data?.length === 0 && <p>{t('There is nothing to look at.')}</p>}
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
      <h1>{t('Offline sales')}</h1>
      {can(user, 'ReviewOfflineSales') && user.type === 'Human' && <Reviews />}
      {user.isOwner && user.type === 'Human' && <Tills />}
    </>
  )
}
