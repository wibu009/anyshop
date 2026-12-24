import { useCallback, useEffect, useRef, useState } from 'react'
import { ShopMap } from '../shop-map'
import { api, ApiError } from '../../../shared/api/client'
import type { Decimal } from '../../../shared/api/types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { positionProblem } from '../../../shared/hooks/use-position'
import { formatClock, formatMoney } from '../../../shared/lib/format'
import type { MapPoint } from '../../../shared/lib/journey'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

interface Delivery {
  shipmentId: string
  number: string
  status: 'OnTheWay' | 'Failed'
  name: string
  phone: string
  address: string | null
  note: string | null
  door: MapPoint | null
  currency: string
  toCollect: Decimal
  goods: string[]
}

/** The customer does not need every step of the driver, and the phone needs its battery. */
const pause = 8_000

/** A device that does not move may stay silent, but the shop forgets a position after three minutes. */
const longestSilence = 60_000

/** Sends the position of this device to one customer, as long as the page stays open. */
function useTrip(onEnded: () => void) {
  const [trip, setTrip] = useState<string>()
  const [here, setHere] = useState<MapPoint>()
  const [sentAt, setSentAt] = useState<string>()
  const [problem, setProblem] = useState('')
  const last = useRef(0)
  const ended = useRef(onEnded)
  useEffect(() => {
    ended.current = onEnded
  })

  useEffect(() => {
    if (!trip) return
    let isOver = false
    let lock: { release: () => Promise<void> } | undefined
    // A phone that goes to sleep stops saying where it is.
    const stayAwake = () => void navigator.wakeLock?.request('screen').then((l) => (isOver ? void l.release() : (lock = l)), () => undefined)
    const wakeAgain = () => document.visibilityState === 'visible' && stayAwake()
    stayAwake()
    document.addEventListener('visibilitychange', wakeAgain)
    let known: (MapPoint & { accuracy: number }) | undefined
    const send = () => {
      if (!known) return
      last.current = Date.now()
      api.post<void>(`/deliveries/${trip}/position`, known).then(
        () => {
          if (isOver) return
          setProblem('')
          setSentAt(new Date().toISOString())
        },
        (e: unknown) => {
          if (isOver) return
          if (e instanceof ApiError && [403, 404, 409].includes(e.status)) {
            // Somebody else ended the delivery, or gave it to another person.
            setProblem(e.message)
            setTrip(undefined)
            ended.current()
          } else setProblem(t('The customer cannot see you right now, because there is no connection. It goes on by itself.'))
        },
      )
    }
    const again = setInterval(() => Date.now() - last.current >= longestSilence && send(), 10_000)
    const watch = navigator.geolocation.watchPosition(
      ({ coords }) => {
        known = { latitude: coords.latitude, longitude: coords.longitude, accuracy: coords.accuracy }
        setHere(known)
        if (Date.now() - last.current >= pause) send()
      },
      (error) => setProblem(positionProblem(error)),
      { enableHighAccuracy: true, maximumAge: 5_000 },
    )
    return () => {
      isOver = true
      navigator.geolocation.clearWatch(watch)
      clearInterval(again)
      document.removeEventListener('visibilitychange', wakeAgain)
      void lock?.release()
      last.current = 0
      setHere(undefined)
      setSentAt(undefined)
      // Whoever leaves the page does not share any more.
      api.post<void>(`/deliveries/${trip}/stop`).catch(() => undefined)
    }
  }, [trip])

  const start = useCallback(async (shipmentId: string) => {
    if (!('geolocation' in navigator)) throw new Error(t('This browser cannot say where it is.'))
    await api.post<void>(`/deliveries/${shipmentId}/start`)
    setProblem('')
    setTrip(shipmentId)
  }, [])
  return { trip, here, sentAt, problem, start, stop: useCallback(() => setTrip(undefined), []) }
}

function DeliveryCard({ delivery, trip, onDone }: { delivery: Delivery; trip: ReturnType<typeof useTrip>; onDone: () => Promise<void> }) {
  const [collected, setCollected] = useState(delivery.toCollect)
  const [reason, setReason] = useState('')
  const { busy, error, run } = useAction()
  const isActive = trip.trip === delivery.shipmentId
  const target = delivery.door ? `${delivery.door.latitude},${delivery.door.longitude}` : (delivery.address ?? '')
  const report = (body: object) =>
    void run(async () => {
      await api.post<void>(`/deliveries/${delivery.shipmentId}/report`, body)
      if (isActive) trip.stop()
      await onDone()
    })
  return (
    <section className="card wide delivery" aria-label={t('Order {number}', { number: delivery.number })}>
      <h2>{delivery.name}</h2>
      <p>
        <a href={`tel:${delivery.phone}`}>{delivery.phone}</a>
        <br />
        {delivery.address}
      </p>
      {delivery.note && <p className="lines">{delivery.note}</p>}
      <p className="muted">
        {delivery.number}: {delivery.goods.join('; ')}
      </p>
      {delivery.toCollect !== '0' && <p className="total">{t('Collect {amount}', { amount: formatMoney(delivery.toCollect, delivery.currency) })}</p>}
      <div className="tools">
        <a className="button secondary" href={`https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(target)}`} target="_blank" rel="noreferrer">
          {t('Show me the way')}
        </a>
        {delivery.status === 'OnTheWay' && !isActive && (
          <button type="button" disabled={busy} onClick={() => void run(() => trip.start(delivery.shipmentId))}>
            {t('Drive to this customer')}
          </button>
        )}
        {delivery.status === 'Failed' && (
          <button type="button" className="secondary" disabled={busy} onClick={() => report({ report: 'TryAgain' })}>
            {t('Try it again')}
          </button>
        )}
      </div>
      {isActive && (
        <div className="trip">
          <p role="status">
            <strong>{t('This customer sees where you are.')}</strong>{' '}
            {trip.sentAt && <span className="muted">{t('Last sent {time}', { time: formatClock(trip.sentAt) })}</span>}
          </p>
          <p className="muted">{t('Keep this page open. Sharing ends when you leave it, stop it, or report the delivery.')}</p>
          {trip.problem && <p className="warning">{trip.problem}</p>}
          {(trip.here || delivery.door) && <ShopMap door={delivery.door} position={trip.here} label={t('Map with your way')} />}
          <button type="button" className="secondary" onClick={trip.stop}>
            {t('Stop sharing')}
          </button>
        </div>
      )}
      {delivery.status === 'OnTheWay' && (
        <>
          <form
            onSubmit={(e) => {
              e.preventDefault()
              // One wrong touch on the street would record money that nobody has.
              if (delivery.toCollect !== '0' && !confirm(t('Did {name} pay you {amount}?', { name: delivery.name, amount: formatMoney(collected, delivery.currency) }))) return
              report({ report: 'Delivered', ...(delivery.toCollect !== '0' && { collected }) })
            }}
          >
            {delivery.toCollect !== '0' && (
              <Field label={t('What the customer paid you')} error={fieldError(error, 'collected')}>
                <MoneyInput value={collected} onChange={setCollected} required />
              </Field>
            )}
            <button disabled={busy}>{t('Delivered')}</button>
          </form>
          <details>
            <summary>{t('It did not work')}</summary>
            <form
              onSubmit={(e) => {
                e.preventDefault()
                report({ report: 'Failed', reason })
              }}
            >
              <Field label={t('Why')} error={fieldError(error, 'reason')}>
                <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} placeholder={t('Nobody at home')} />
              </Field>
              <button className="secondary" disabled={busy}>
                {t('The delivery failed')}
              </button>
            </form>
          </details>
        </>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

/** What the signed-in person brings to customers. Made for a phone. */
export function DeliveriesPage() {
  const deliveries = useLoad<Delivery[]>('/deliveries')
  const { reload } = deliveries
  const trip = useTrip(() => void reload())
  useEffect(() => {
    // The office adds and cancels deliveries while somebody is on the way.
    const timer = setInterval(() => document.visibilityState === 'visible' && void reload(), 60_000)
    return () => clearInterval(timer)
  }, [reload])
  return (
    <>
      <h1>{t('My deliveries')}</h1>
      <ErrorBox error={deliveries.error} />
      {trip.problem && !trip.trip && (
        <p className="warning" role="status">
          {trip.problem}
        </p>
      )}
      {deliveries.data?.length === 0 && <p>{t('Nothing to deliver right now. Orders appear here when somebody gives them to you.')}</p>}
      {deliveries.data?.map((delivery) => (
        <DeliveryCard key={`${delivery.shipmentId} ${delivery.status}`} delivery={delivery} trip={trip} onDone={deliveries.reload} />
      ))}
    </>
  )
}
