import { formatDay } from './format'
import { t } from '../i18n/t'

/** Something that happened to an order on its way to the customer. */
export interface JourneyStep {
  kind: string
  /** Who has the goods, or where they are. */
  place: string | null
  note: string | null
  at: string
}

export interface MapPoint {
  latitude: number
  longitude: number
}

export interface DeliveryMap {
  shop: MapPoint | null
  door: MapPoint | null
  position: (MapPoint & { accuracy: number | null; at: string }) | null
  /** Where the pictures of the map come from. */
  tiles: string
  canShowDoor: boolean
}

const names: Record<string, string> = {
  Ordered: t('Ordered'),
  Paid: t('Paid'),
  DepositPaid: t('Deposit paid'),
  Packed: t('Packed'),
  Sent: t('Left the shop'),
  AtPlace: t('Arrived at a place on the way'),
  Moving: t('On the road, between the places of the carrier'),
  OutForDelivery: t('On the way to the door'),
  Delayed: t('It takes longer than planned'),
  Failed: t('Nobody could take the goods'),
  TryAgain: t('It is tried again'),
  Delivered: t('Delivered'),
  PickedUp: t('Picked up'),
  CameBack: t('Back in the shop'),
  Cancelled: t('Cancelled'),
}

export function describeStep({ kind, place }: JourneyStep) {
  if (kind === 'AtPlace' && place) return t('Arrived: {place}', { place })
  if (kind === 'Sent' && place) return place === 'Own delivery' ? t('Left the shop. We bring it ourselves') : t('Handed to {carrier}', { carrier: place })
  return place ? `${names[kind] ?? kind}, ${place}` : (names[kind] ?? kind)
}

/** One day, or the first and the last one. */
export const describeDays = ({ from, until }: { from: string; until: string }) =>
  from === until ? formatDay(until) : t('{from} to {to}', { from: formatDay(from), to: formatDay(until) })

/** As the crow flies, in meters. */
export function distance(a: MapPoint, b: MapPoint) {
  const radians = (degrees: number) => (degrees * Math.PI) / 180
  const [north, east] = [radians(b.latitude - a.latitude), radians(b.longitude - a.longitude)]
  const part = Math.sin(north / 2) ** 2 + Math.cos(radians(a.latitude)) * Math.cos(radians(b.latitude)) * Math.sin(east / 2) ** 2
  return 2 * 6_371_000 * Math.asin(Math.sqrt(part))
}

export const describeDistance = (meters: number) =>
  meters < 1000 ? t('{meters} m', { meters: String(Math.max(50, Math.round(meters / 50) * 50)) }) : t('{kilometers} km', { kilometers: (meters / 1000).toFixed(meters < 10_000 ? 1 : 0) })
