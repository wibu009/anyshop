import { useCallback, useEffect, useState } from 'react'
import type { TrackedOrder } from '../types'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { usePosition } from '../../shared/hooks/use-position'
import { describeDays, describeDistance, distance, type DeliveryMap, type MapPoint } from '../../shared/lib/journey'
import { formatClock } from '../../shared/lib/format'
import { DeliveryMapView } from '../../shared/ui/delivery-map'
import { ErrorBox } from '../../shared/ui/error-box'
import { Journey } from '../../shared/ui/journey'
import { t } from '../../shared/i18n/t'

/** Asks often while somebody brings the goods, and seldom before. */
const [often, seldom] = [8_000, 60_000]

function useDeliveryMap(token: string, isActive: boolean) {
  const [found, setFound] = useState<DeliveryMap>()
  const load = useCallback(() => api.post<DeliveryMap>('/web-shop/orders/where', { token }).then(setFound, () => undefined), [token])
  const wait = found?.position ? often : seldom
  useEffect(() => {
    if (!isActive) return
    void load()
  }, [isActive, load])
  useEffect(() => {
    if (!isActive) return
    const timer = setInterval(() => document.visibilityState === 'visible' && void load(), wait)
    return () => clearInterval(timer)
  }, [isActive, wait, load])
  return [found, load] as const
}

/** The customer shows the door, so the person who delivers finds it. */
function DoorPicker({ token, found, onSaved }: { token: string; found: DeliveryMap; onSaved: () => void }) {
  const [door, setDoor] = useState<MapPoint | null>(found.door)
  const { busy, error, run } = useAction()
  const here = usePosition()
  return (
    <div className="door-picker">
      <p>{t('Tap your door on the map. Only the shop and whoever brings your order can see it.')}</p>
      <DeliveryMapView shop={found.shop} door={door} tiles={found.tiles} onPick={setDoor} label={t('Map to show your door')} />
      <div className="actions">
        <button type="button" className="button second" disabled={here.busy} onClick={() => here.ask(setDoor)}>
          {t('I am at the door now')}
        </button>
        <button
          type="button"
          className="button"
          disabled={busy || !door}
          onClick={() =>
            void run(async () => {
              await api.post<void>('/web-shop/orders/door', { token, ...door })
              onSaved()
            })
          }
        >
          {t('Save the door')}
        </button>
      </div>
      {here.problem && <p className="notice">{here.problem}</p>}
      <ErrorBox error={error} />
    </div>
  )
}

/** When the goods arrive, where they are, and what happened to them so far. */
export function Follow({ order, token }: { order: TrackedOrder; token: string }) {
  const { arrives } = order
  const isDelivery = order.delivery === 'Delivery'
  const isOnTheWay = order.stage === 'OnTheWay'
  const [found, reload] = useDeliveryMap(token, isDelivery && (isOnTheWay || order.stage === 'Preparing' || order.stage === 'WaitingForPayment'))
  const [isPicking, setIsPicking] = useState(false)
  const position = isOnTheWay ? found?.position : null
  return (
    <section className="panel follow">
      {arrives && (
        <p className="arrives">
          <span>{order.delivery === 'Pickup' ? t('Ready to be picked up') : t('Arrives')}</span>
          <strong>{describeDays(arrives)}</strong>
        </p>
      )}
      {order.isLate && <p className="notice">{t('This takes longer than we planned. We are sorry. Contact the shop if you hear nothing soon.')}</p>}
      {order.pickupAt && order.stage !== 'Done' && order.stage !== 'Cancelled' && (
        <p>
          {t('Pick it up here: {place}', { place: <strong>{order.pickupAt.name}</strong> })}
          {order.pickupAt.address && <span className="lines"> {order.pickupAt.address}</span>}
        </p>
      )}
      {position && found && (
        <div role="status">
          <p>
            <strong>{found.door ? t('Your order is about {distance} away.', { distance: describeDistance(distance(position, found.door)) }) : t('Your order is on its way to you now.')}</strong>{' '}
            <span className="muted">{t('Seen at {time}', { time: formatClock(position.at) })}</span>
          </p>
          <DeliveryMapView shop={found.shop} door={found.door} position={position} tiles={found.tiles} label={t('Map with your order')} />
        </div>
      )}
      {found?.canShowDoor &&
        (isPicking ? (
          <DoorPicker
            token={token}
            found={found}
            onSaved={() => {
              setIsPicking(false)
              void reload()
            }}
          />
        ) : (
          <p>
            {found.door ? t('We know where your door is.') : t('Is your door hard to find?')}{' '}
            <button type="button" className="plain" onClick={() => setIsPicking(true)}>
              {found.door ? t('Move the pin') : t('Show it on a map')}
            </button>
          </p>
        ))}
      <Journey steps={order.journey} />
    </section>
  )
}
