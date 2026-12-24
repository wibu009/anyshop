import { useState } from 'react'
import type { Location } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { usePosition } from '../../../shared/hooks/use-position'
import type { MapPoint } from '../../../shared/lib/journey'
import { ShopMap } from '../../online/shop-map'

function LocationForm({ initial, onSaved }: { initial?: Location; onSaved: () => Promise<void> }) {
  const [id, setId] = useState(() => initial?.id ?? crypto.randomUUID())
  const [name, setName] = useState(initial?.name ?? '')
  const [address, setAddress] = useState(initial?.address ?? '')
  const [point, setPoint] = useState<MapPoint | null>(initial && initial.latitude !== null && initial.longitude !== null ? { latitude: initial.latitude, longitude: initial.longitude } : null)
  const [isMapOpen, setIsMapOpen] = useState(false)
  const here = usePosition()
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          if (initial) await api.put(`/locations/${id}`, { name, address, ...point })
          else {
            await api.post('/locations', { id, name, address, ...point })
            setId(crypto.randomUUID())
            setName('')
            setAddress('')
            setPoint(null)
          }
          await onSaved()
        })
      }}
    >
      <h2>{initial ? t('Change {name}', { name: initial.name }) : t('Add a location')}</h2>
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
      </Field>
      <Field label={t('Address on its receipts (optional)')} error={fieldError(error, 'address')}>
        <textarea value={address} rows={2} onChange={(e) => setAddress(e.target.value)} maxLength={300} />
      </Field>
      {isMapOpen ? (
        <>
          <p className="muted">{t('Tap the place on the map. Customers see it when they follow a delivery.')}</p>
          <ShopMap shop={point} onPick={setPoint} label={t('Map to show the location')} />
          <button type="button" className="secondary" disabled={here.busy} onClick={() => here.ask(setPoint)}>
            {t('I am there now')}
          </button>{' '}
          {point && (
            <button type="button" className="secondary" onClick={() => setPoint(null)}>
              {t('Take it off the map')}
            </button>
          )}
          {here.problem && <p className="warning">{here.problem}</p>}
        </>
      ) : (
        <p>
          <button type="button" className="secondary" onClick={() => setIsMapOpen(true)}>
            {point ? t('Move it on the map') : t('Show it on the map')}
          </button>
        </p>
      )}
      <button disabled={busy}>{initial ? t('Save the location') : t('Add the location')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** The places where the shop sells or keeps goods. */
export function LocationsPage() {
  const locations = useLoad<Location[]>('/locations')
  const [editing, setEditing] = useState<Location>()
  const { busy, error, run } = useAction()
  const change = (location: Location, what: 'close' | 'open') =>
    void run(async () => {
      await api.post(`/locations/${location.id}/${what}`)
      await locations.reload()
    })
  return (
    <>
      <h1>{t('Locations')}</h1>
      <p className="muted">{t('Shops and storerooms. Each one has its own stock and cash registers. Staff who do not work at all locations only see their own.')}</p>
      <ErrorBox error={locations.error ?? error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Name')}</th>
              <th>{t('Address')}</th>
              <th>{t('Status')}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {locations.data?.map((location) => (
              <tr key={location.id}>
                <td>{location.name}</td>
                <td className="lines">{location.address ?? '—'}</td>
                <td>
                  <span className="state" data-tone={location.isClosed ? undefined : 'good'}>
                    {location.isClosed ? t('Closed') : t('Open#state')}
                  </span>
                  {location.sellsOnline && <div className="muted">{t('The web shop sells from here')}</div>}
                </td>
                <td>
                  <div className="tools">
                    <button type="button" className="secondary" aria-label={t('Change {name}', { name: location.name })} onClick={() => setEditing(location)}>
                      {t('Change')}
                    </button>
                    {location.isClosed ? (
                      <button type="button" className="secondary" aria-label={t('Open {name} again', { name: location.name })} disabled={busy} onClick={() => change(location, 'open')}>
                        {t('Open again')}
                      </button>
                    ) : (
                      <button
                        type="button"
                        className="secondary"
                        aria-label={t('Close {name}', { name: location.name })}
                        disabled={busy}
                        onClick={() => confirm(t('Close {name}? Its history stays, and you can open it again.', { name: location.name })) && change(location, 'close')}
                      >
                        {t('Close')}
                      </button>
                    )}
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <LocationForm
        key={editing?.id ?? 'new'}
        initial={editing}
        onSaved={async () => {
          setEditing(undefined)
          await locations.reload()
        }}
      />
      {editing && (
        <button type="button" className="secondary" onClick={() => setEditing(undefined)}>
          {t('Cancel')}
        </button>
      )}
    </>
  )
}
