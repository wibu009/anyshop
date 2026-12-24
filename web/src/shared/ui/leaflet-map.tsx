import { useEffect, useRef } from 'react'
import { divIcon, map as createMap, marker, tileLayer, type Map as LeafletMap, type Marker } from 'leaflet'
import 'leaflet/dist/leaflet.css'
import './map.css'
import type { MapProps } from './delivery-map'
import type { MapPoint } from '../lib/journey'
import { t } from '../i18n/t'

const names = { shop: t('The shop'), door: t('The door'), position: t('Your order') }
type Kind = keyof typeof names

const standardTiles = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'
const at = (point: MapPoint): [number, number] => [point.latitude, point.longitude]

export default function LeafletMapView({ shop, door, position, tiles = standardTiles, onPick, label }: MapProps) {
  const box = useRef<HTMLDivElement>(null)
  const map = useRef<LeafletMap>(undefined)
  const markers = useRef<Partial<Record<Kind, Marker>>>({})
  const pick = useRef(onPick)
  useEffect(() => {
    pick.current = onPick
  })

  useEffect(() => {
    const created = createMap(box.current!, { zoomControl: true, attributionControl: tiles !== '' })
    // Something to look at until the first place is known.
    created.setView([16, 106], 4)
    created.attributionControl?.setPrefix(false)
    if (tiles) tileLayer(tiles, { maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>' }).addTo(created)
    created.on('click', (e) => pick.current?.({ latitude: e.latlng.lat, longitude: e.latlng.wrap().lng }))
    map.current = created
    return () => {
      created.remove()
      map.current = undefined
      markers.current = {}
    }
  }, [tiles])

  useEffect(() => {
    const current = map.current
    if (!current) return
    const known = { shop, door, position }
    let isNew = false
    for (const kind of Object.keys(names) as Kind[]) {
      const point = known[kind]
      const old = markers.current[kind]
      if (!point) {
        old?.remove()
        delete markers.current[kind]
      } else if (old) old.setLatLng(at(point))
      else {
        const icon = divIcon({ className: `pin pin-${kind}`, html: '<i></i>', iconSize: [28, 28], iconAnchor: [14, kind === 'position' ? 14 : 28] })
        markers.current[kind] = marker(at(point), { icon, title: names[kind], alt: names[kind], keyboard: false, zIndexOffset: kind === 'position' ? 1000 : 0 }).addTo(current)
        isNew = true
      }
    }
    const points = Object.values(known).filter((p) => p != null).map(at)
    if (isNew) current.fitBounds(points, { padding: [40, 40], maxZoom: 16, animate: false })
    // Whoever looks at another part of the map keeps it, unless the goods would leave the screen.
    else if (position && !current.getBounds().contains(at(position))) current.panTo(at(position))
  }, [shop, door, position, tiles])

  return (
    <div className="map-frame">
      <div ref={box} className="map" role="region" aria-label={label} />
      {onPick && (
        <button
          type="button"
          className="map-middle"
          onClick={() => {
            const middle = map.current!.getCenter().wrap()
            onPick({ latitude: middle.lat, longitude: middle.lng })
          }}
        >
          {t('Put the pin in the middle')}
        </button>
      )}
    </div>
  )
}
