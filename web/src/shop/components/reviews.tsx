import { useEffect, useState } from 'react'
import { Stars } from './stars'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { formatDate } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import type { TrackedOrder } from '../types'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'

interface Review {
  rating: number
  text: string | null
  name: string
  createdAt: string
}

/** As many as the server sends at once. */
const pageSize = 10

interface Page {
  average: string
  count: number
  reviews: Review[]
}

/** What customers wrote about a product. */
export function Reviews({ productId }: { productId: string }) {
  const [page, setPage] = useState<Page>()
  const { busy, error, run } = useAction()
  const load = (turn: number) => api.get<Page>(`/web-shop/reviews?product=${productId}&page=${turn}`)
  useEffect(() => {
    let current = true
    // The product can be bought without them.
    load(1).then((first) => current && setPage(first), () => undefined)
    return () => {
      current = false
    }
  }, [productId])
  if (!page || page.count === 0) return null
  return (
    <section id="reviews" className="reviews" aria-label={t('Reviews')}>
      <h2>{t('What customers say')}</h2>
      <p>
        <Stars average={page.average} count={page.count} />
      </p>
      <ul>
        {page.reviews.map((review, i) => (
          <li key={i}>
            <p>
              <Stars average={review.rating} /> {review.name && <strong>{review.name}</strong>} <small className="muted">{formatDate(review.createdAt.slice(0, 10))}</small>
            </p>
            {review.text && <p className="lines">{review.text}</p>}
          </li>
        ))}
      </ul>
      {page.reviews.length < page.count && (
        <button type="button" className="plain" disabled={busy} onClick={() => void run(async () => {
          const next = await load(Math.floor(page.reviews.length / pageSize) + 1)
          setPage({ ...next, reviews: [...page.reviews, ...next.reviews] })
        })}>
          {t('Show more')}
        </button>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

function ReviewForm({ item, token, name: firstName, onSaved }: { item: TrackedOrder['toReview'][number]; token: string; name: string; onSaved: () => void }) {
  const [rating, setRating] = useState(item.rating ?? 0)
  const [text, setText] = useState(item.text ?? '')
  const [name, setName] = useState(item.writtenBy ?? firstName)
  const { busy, error, run } = useAction()
  return (
    <details>
      <summary>
        {item.name}{' '}
        {item.rating ? <span className="muted">{item.status === 'Approved' ? t('Thank you, others can read it') : item.status === 'Rejected' ? t('The shop does not show it') : t('Thank you, the shop reads it first')}</span> : null}
      </summary>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>('/web-shop/reviews', { token, productId: item.productId, rating, name, ...(text.trim() && { text }) })
            onSaved()
          })
        }}
      >
        <fieldset className="choose-stars">
          <legend>{t('How do you like {name}?', { name: item.name })}</legend>
          {[1, 2, 3, 4, 5].map((n) => (
            <label key={n} data-on={n <= rating}>
              <input type="radio" name={`rating ${item.productId}`} value={n} checked={rating === n} onChange={() => setRating(n)} required />
              <span aria-hidden="true">★</span>
              <span className="hidden">{t('{n} of 5', { n })}</span>
            </label>
          ))}
        </fieldset>
        <Field label={t('Your words (optional)')} error={fieldError(error, 'text')}>
          <textarea value={text} onChange={(e) => setText(e.target.value)} rows={3} maxLength={2000} />
        </Field>
        <Field label={t('Your name, as others see it')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={60} />
        </Field>
        <button className="button" disabled={busy || rating === 0}>
          {t('Send the review')}
        </button>
        <ErrorBox error={error} />
      </form>
    </details>
  )
}

/** On the page of an order, because its link proves that the customer bought the products. */
export function WriteReviews({ order, token, onSaved }: { order: TrackedOrder; token: string; onSaved: () => void }) {
  if (order.toReview.length === 0) return null
  return (
    <section className="panel write-reviews">
      <h2>{t('How do you like it?')}</h2>
      {order.toReview.map((item) => (
        <ReviewForm key={`${item.productId} ${item.status}`} item={item} token={token} name={order.contactName.split(' ').at(-1) ?? ''} onSaved={onSaved} />
      ))}
    </section>
  )
}
