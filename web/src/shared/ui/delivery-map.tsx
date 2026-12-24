import { lazy, Suspense } from 'react'
import type { MapPoint } from '../lib/journey'
import { ErrorBoundary } from './error-boundary'

export interface MapProps {
  shop?: MapPoint | null
  door?: MapPoint | null
  position?: (MapPoint & { accuracy?: number | null }) | null
  /** Where the pictures come from. Empty for a map without pictures. The shop decides. */
  tiles: string
  /** Lets somebody choose a place. */
  onPick?: (point: MapPoint) => void
  label: string
}

const LeafletMap = lazy(() => import('./leaflet-map'))

/** A map. Its code is large, so it only loads where somebody looks at one. */
export const DeliveryMapView = (props: MapProps) => (
  <ErrorBoundary>
    <Suspense fallback={<div className="map" aria-busy="true" />}>
      <LeafletMap {...props} />
    </Suspense>
  </ErrorBoundary>
)
