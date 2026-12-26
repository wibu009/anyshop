import { useState } from 'react'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import type { Actor } from '../../../shared/api/types'
import { t } from '../../../shared/i18n/t'

interface Review {
  id: string
  product: string
  orderId: string
  orderNumber: string
  rating: number
  text: string | null
  name: string
  status: 'Waiting' | 'Approved' | 'Rejected'
  createdAt: string
  decidedBy: Actor | null
}

const statusNames: Record<Review['status'], string> = { Waiting: t('Waits for you'), Approved: t('Everybody can read it'), Rejected: t('Not shown') }

function ReviewCard({ review, onDone }: { review: Review; onDone: () => Promise<void> }) {
  const { busy, error, run } = useAction()
  const decide = (isApproved: boolean) => void run(async () => (await api.post<void>(`/reviews/${review.id}/decide`, { isApproved, ...(review.text && { text: review.text }) }), onDone()))
  return (
    <article className="card wide" aria-label={t('Review of {product} by {name}', { product: review.product, name: review.name || t('somebody') })}>
      <h2>{review.product}</h2>
      <p>
        <span aria-hidden="true">{'★'.repeat(review.rating)}{'☆'.repeat(5 - review.rating)}</span> {t('{n} of 5', { n: review.rating })}, {review.name || t('somebody')}
      </p>
      {review.text && <p className="lines">{review.text}</p>}
      <p className="muted">
        {formatTime(review.createdAt)}, <a href={`#/orders/${review.orderId}`}>{review.orderNumber}</a>. {statusNames[review.status]}
        {review.decidedBy && (
          <>
            , <ActorName actor={review.decidedBy} />
          </>
        )}
      </p>
      <p className="tools">
        {review.status !== 'Approved' && (
          <button type="button" disabled={busy} onClick={() => decide(true)}>
            {t('Show it to everybody')}
          </button>
        )}
        {review.status !== 'Rejected' && (
          <button type="button" className="secondary" disabled={busy} onClick={() => decide(false)}>
            {t('Do not show it')}
          </button>
        )}
      </p>
      <ErrorBox error={error} />
    </article>
  )
}

/** What customers wrote about products. Nobody sees it before somebody of the shop has read it. */
export function ReviewsPage() {
  const [isAll, setIsAll] = useState(false)
  const { data, error, reload } = useLoad<Review[]>(`/reviews?waiting=${!isAll}`)
  return (
    <>
      <h1>{t('Reviews')}</h1>
      <p className="muted">{t('Only people who got the product can write. Do not hide a review because it is honest: hide what insults somebody, names a person or is not about the product.')}</p>
      <Field label={t('Show')}>
        <select value={isAll ? 'all' : 'waiting'} onChange={(e) => setIsAll(e.target.value === 'all')}>
          <option value="waiting">{t('What waits for a decision')}</option>
          <option value="all">{t('All, the newest first')}</option>
        </select>
      </Field>
      <ErrorBox error={error} />
      {data?.length === 0 && <p>{isAll ? t('Nobody has written anything yet.') : t('Nothing waits for you.')}</p>}
      {data?.map((review) => (
        <ReviewCard key={`${review.id} ${review.status} ${review.createdAt}`} review={review} onDone={reload} />
      ))}
    </>
  )
}
