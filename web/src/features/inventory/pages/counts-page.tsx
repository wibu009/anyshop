import { useState } from 'react'
import { LocationSelect } from '../location-select'
import type { Count, CountSummary, Location } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

export function CountsPage() {
  const counts = useLoad<CountSummary[]>('/stock-counts')
  const locations = useLoad<Location[]>('/locations')
  const [locationId, setLocationId] = useState('')
  const [requestId] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  return (
    <>
      <h1>{t('Count stock')}</h1>
      <p className="muted">
        {t('The shop can stay open while you count. Sales and receipts in the meantime are kept, and only the difference to what was on the shelf at the start is corrected.')}
      </p>
      <ErrorBox error={counts.error ?? locations.error} />
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const count = await api.post<Count>('/stock-counts', { id: requestId, locationId })
            window.location.hash = `#/count/${count.id}`
          })
        }}
      >
        <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} />
        <button disabled={busy}>{t('Start counting')}</button>
        <ErrorBox error={error} />
      </form>
      <h2>{t('Counts')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Started')}</th>
              <th>{t('Location')}</th>
              <th>{t('Status')}</th>
              <th>{t('By')}</th>
            </tr>
          </thead>
          <tbody>
            {counts.data?.map((c) => (
              <tr key={c.id}>
                <td>
                  <a href={`#/count/${c.id}`}>{formatTime(c.startedAt)}</a>
                </td>
                <td>{locations.data?.find((l) => l.id === c.locationId)?.name}</td>
                <td>{say(c.status)}</td>
                <td>
                  <ActorName actor={c.actor} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
