import { useCallback, useEffect, useState } from 'react'
import { NotFound } from './not-found'
import { useTitle } from '../use-title'
import { api, ApiError } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { formatDate, formatMoney, formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

type Status = 'Received' | 'Working' | 'WaitingForParts' | 'WaitingForCustomer' | 'Declined' | 'Ready' | 'HandedOver' | 'GivenBack'

interface TrackedRepair {
  number: string
  item: string
  status: Status
  isUnderWarranty: boolean
  currency: string
  estimate: string | null
  promisedOn: string | null
  createdAt: string
  canAnswer: boolean
  steps: { status: Status; note: string | null; at: string; estimate: string | null }[]
  place: { name: string; address: string }
}

const messages: Record<Status, [title: string, text: string]> = {
  Received: [t('We have it'), t('Somebody looks at it soon.')],
  Working: [t('We are working on it'), ''],
  WaitingForParts: [t('We wait for parts'), t('It goes on as soon as they are here.')],
  WaitingForCustomer: [t('We need your answer'), ''],
  Declined: [t('We do not repair it'), t('You can pick it up as it is.')],
  Ready: [t('It is ready'), t('You can pick it up now. Please bring the slip.')],
  HandedOver: [t('You have it back'), t('Enjoy it!')],
  GivenBack: [t('You have it back'), t('It was not repaired.')],
}

/** How far a repair is, for whoever has the slip. */
export function RepairPage({ token }: { token: string }) {
  const [repair, setRepair] = useState<TrackedRepair>()
  const [error, setError] = useState<unknown>()
  const answering = useAction()
  useTitle(repair ? t('Repair {number}', { number: repair.number }) : t('Repair'))
  const load = useCallback(() => api.post<TrackedRepair>('/web-shop/repairs/track', { token }).then((found) => (setRepair(found), setError(undefined)), setError), [token])
  useEffect(() => {
    void load()
  }, [load])
  if (!repair) {
    if (error instanceof ApiError && error.status === 404) return <NotFound what={t('repair')} />
    return error ? <div className="inner simple"><ErrorBox error={error} /></div> : <div className="loading" aria-busy="true" />
  }
  const [title, text] = messages[repair.status]
  const answer = (agrees: boolean) =>
    void answering.run(async () => {
      try {
        await api.post<void>('/web-shop/repairs/answer', { token, agrees, ...(repair.estimate && { estimate: repair.estimate }) })
      } finally {
        // After a refusal, the page shows what has changed.
        await load()
      }
    })
  const isOver = ['HandedOver', 'GivenBack'].includes(repair.status)
  return (
    <div className="inner order-page">
      <p className="eyebrow">{t('Repair {number}', { number: repair.number })}</p>
      <h1>{title}</h1>
      {text && <p className="lead">{text}</p>}
      {repair.canAnswer && (
        <section className="panel repair-question">
          <h2>{repair.estimate ? t('Shall we repair it for about {amount}?', { amount: formatMoney(repair.estimate, repair.currency) }) : t('Shall we go on?')}</h2>
          {repair.steps.at(-1)?.note && <p className="lines">{repair.steps.at(-1)!.note}</p>}
          <p>
            <button type="button" className="button" disabled={answering.busy} onClick={() => answer(true)}>
              {t('Yes, repair it')}
            </button>{' '}
            <button type="button" className="plain" disabled={answering.busy} onClick={() => confirm(t('Take it back without a repair?')) && answer(false)}>
              {t('No, I take it back')}
            </button>
          </p>
          <ErrorBox error={answering.error} />
        </section>
      )}
      <div className="two-columns">
        <div>
          <h2>{repair.item}</h2>
          <ol className="repair-way">
            {[...repair.steps].reverse().map((step, i) => (
              <li key={step.at + i} aria-current={i === 0 ? 'step' : undefined}>
                <strong>{messages[step.status][0]}</strong>
                <small className="muted">{formatTime(step.at)}</small>
                {step.estimate && <span>{t('About {amount}', { amount: formatMoney(step.estimate, repair.currency) })}</span>}
                {step.note && <p className="lines">{step.note}</p>}
              </li>
            ))}
          </ol>
        </div>
        <aside className="panel">
          <dl className="totals">
            {(repair.isUnderWarranty || repair.estimate) && (
              <div>
                <dt>{t('Costs')}</dt>
                <dd>{repair.isUnderWarranty ? t('Nothing, it is under warranty') : t('About {amount}', { amount: formatMoney(repair.estimate!, repair.currency) })}</dd>
              </div>
            )}
            {repair.promisedOn && !isOver && repair.status !== 'Ready' && (
              <div>
                <dt>{t('Should be ready on')}</dt>
                <dd>{formatDate(repair.promisedOn)}</dd>
              </div>
            )}
            <div>
              <dt>{t('Where it is')}</dt>
              <dd>{isOver ? t('With you') : [repair.place.name, repair.place.address].filter(Boolean).join(', ')}</dd>
            </div>
          </dl>
        </aside>
      </div>
    </div>
  )
}
