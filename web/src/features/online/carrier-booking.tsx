import { useEffect, useState } from 'react'
import type { Booking, OnlineOrder } from './types'
import type { Order } from '../orders/types'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { PlaceFields } from '../../shared/ui/place-fields'
import { say } from '../../shared/i18n/say'
import { t } from '../../shared/i18n/t'

/** What a connected carrier needs to know about a parcel, as far as the shop knows it already. */
export interface Parcel {
  carriers: { id: string; name: string; isTest: boolean }[]
  /** null for people who may not see addresses. */
  street: string | null
  ward: string | null
  province: string | null
  weight: number
  isWeightGuessed: boolean
  length: number
  width: number
  height: number
}

/** Asks a connected carrier to come. The goods stay in the stock until it has them. */
export function BookForm({ order, online, parcel, carrierId, onChanged }: { order: Order; online: OnlineOrder; parcel: Parcel; carrierId: string; onChanged: (order: Order) => void }) {
  const [id] = useState(() => crypto.randomUUID())
  const [box, setBox] = useState({ weight: String(parcel.weight), length: String(parcel.length), width: String(parcel.width), height: String(parcel.height) })
  const [street, setStreet] = useState(parcel.street ?? '')
  const [place, setPlace] = useState({ province: parcel.province ?? '', ward: parcel.ward ?? '' })
  const [mayOpen, setMayOpen] = useState(false)
  const [note, setNote] = useState('')
  const seesAddress = parcel.street !== null
  const isKnown = Boolean(parcel.ward)
  const { busy, error, run } = useAction()
  const carrier = parcel.carriers.find((c) => c.id === carrierId)!
  const size = (key: keyof typeof box, label: string) => (
    <Field label={label} error={fieldError(error, key)}>
      <input inputMode="numeric" pattern="[0-9]+" value={box[key]} onChange={(e) => setBox((all) => ({ ...all, [key]: e.target.value }))} required />
    </Field>
  )
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          const numbers = Object.fromEntries(Object.entries(box).map(([key, value]) => [key, Number(value)]))
          onChanged(await api.post<Order>('/carrier-bookings', { id, orderId: order.id, carrierId, ...numbers, mayOpen, ...(note.trim() && { note }), ...(seesAddress && { street, ...place }) }))
        })
      }}
    >
      {carrier.isTest && <p className="warning">{t('{name} is connected to its test system. Nobody comes for the parcel.', { name: carrier.name })}</p>}
      <p>{online.due === '0' ? t('Everything is paid, so the carrier collects nothing.') : t('The carrier has to collect {due}.', { due: formatMoney(online.due, order.currency) })}</p>
      {seesAddress && (
        <details open={!isKnown || Boolean(fieldError(error, 'ward') ?? fieldError(error, 'street'))}>
          <summary>{isKnown ? t('To: {address}', { address: online.contact.address ?? '' }) : t('Complete the address')}</summary>
          <Field label={t('Number and street')} error={fieldError(error, 'street')}>
            <input value={street} onChange={(e) => setStreet(e.target.value)} required maxLength={300} />
          </Field>
          <PlaceFields place={place} onChange={setPlace} error={fieldError(error, 'ward')} />
        </details>
      )}
      <div className="fields-in-row">
        {size('weight', t('Weight in grams'))}
        {size('length', t('Length in cm'))}
        {size('width', t('Width in cm'))}
        {size('height', t('Height in cm'))}
      </div>
      {parcel.isWeightGuessed && <p className="muted">{t('Some of these products have no weight yet, so this one is a guess. Weigh the parcel: a wrong weight changes the fee.')}</p>}
      <label className="check">
        <input type="checkbox" checked={mayOpen} onChange={(e) => setMayOpen(e.target.checked)} /> {t('The customer may look inside before paying')}
      </label>
      <Field label={t('Note for the driver (optional)')} error={fieldError(error, 'note')}>
        <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={120} />
      </Field>
      <button disabled={busy}>{t('Ask {name} to come', { name: carrier.name })}</button>
      <ErrorBox error={error} />
    </form>
  )
}

const states: Record<Booking['status'], [text: string, tone?: string]> = {
  Waiting: [t('The carrier is being asked'), 'wait'],
  Booked: [t('The carrier comes for it'), 'good'],
  Cancelling: [t('The pick-up is being cancelled'), 'wait'],
  Gone: [t('The carrier has it')],
  Cancelled: [t('The carrier does not come')],
  Refused: [t('The carrier refused it'), 'bad'],
}

/** What the shop agreed with a carrier, and how far it is. The carrier says every step by itself. */
export function BookingCard({ order, booking, onChanged, onRefresh }: { order: Order; booking: Booking; onChanged: (order: Order) => void; onRefresh: () => void }) {
  const user = useUser()
  const { busy, error, run } = useAction()
  const [state, tone] = states[booking.status]
  const isOpen = ['Waiting', 'Booked', 'Cancelling'].includes(booking.status)
  const isAsking = booking.status === 'Waiting' || booking.status === 'Cancelling'
  // The answer of the carrier comes within seconds. The driver takes longer.
  useEffect(() => {
    if (!isAsking && booking.status !== 'Booked') return
    const timer = setInterval(() => document.visibilityState === 'visible' && onRefresh(), isAsking ? 2_000 : 10_000)
    return () => clearInterval(timer)
  }, [isAsking, booking.status, onRefresh])
  const print = () =>
    run(async () => {
      // Opened by the click itself, because browsers block a window that opens later.
      const page = window.open('', '_blank')
      // The page of the carrier must not reach back into this one.
      if (page) page.opener = null
      try {
        const label = await api.open(`/carrier-bookings/${booking.id}/label`)
        if (page) page.location.href = label
      } catch (e) {
        page?.close()
        throw e
      }
    })
  return (
    <section className="card">
      <h3>
        {booking.carrier} {booking.trackingCode}
      </h3>
      <p>
        <span className="state" data-tone={tone}>
          {state}
        </span>{' '}
        <span className="muted">
          {t('Asked {time} by', { time: formatTime(booking.createdAt) })} <ActorName actor={booking.actor} />
        </span>
      </p>
      {booking.isTest && <p className="warning">{t('This is the test system of the carrier. Nobody comes.')}</p>}
      {booking.problem && <p className={booking.status === 'Refused' ? 'error' : 'warning'}>{say(booking.problem)}</p>}
      {can(user, 'ManageOnlineOrders') && booking.problem && (isOpen || booking.needsLook) && (
        <p>
          <button
            type="button"
            className="secondary"
            disabled={busy}
            onClick={() => (!isOpen || confirm(t('Is the parcel still in the shop, and is nobody coming for it? Look in the portal of the carrier first. After this, the order can be sent in another way or cancelled.'))) && void run(async () => onChanged(await api.post<Order>(`/carrier-bookings/${booking.id}/settle`)))}
          >
            {isOpen ? t('The carrier does not have it, free the order') : t('I have looked at it')}
          </button>
        </p>
      )}
      <p>
        {booking.toCollect !== '0' && t('It collects {amount}.', { amount: formatMoney(booking.toCollect, order.currency) })}{' '}
        {booking.fee && t('Its fee for the shop is {amount}.', { amount: formatMoney(booking.fee, order.currency) })}
      </p>
      {can(user, 'ManageOnlineOrders') && (
        <p>
          {(booking.status === 'Booked' || booking.status === 'Gone') && (
            <button type="button" className={booking.status === 'Booked' ? undefined : 'secondary'} disabled={busy} onClick={() => void print()}>
              {t('Print the label')}
            </button>
          )}{' '}
          {(booking.status === 'Booked' || booking.status === 'Waiting') && (
            <button type="button" className="secondary" disabled={busy} onClick={() => void run(async () => onChanged(await api.post<Order>(`/carrier-bookings/${booking.id}/cancel`)))}>
              {t('Cancel the pick-up')}
            </button>
          )}
        </p>
      )}
      <ErrorBox error={error} />
    </section>
  )
}
