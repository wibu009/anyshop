import { useMemo, useState } from 'react'
import { renderSVG } from 'uqr'
import type { Setting } from '../../configuration/types'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { shopName } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

interface TableCode {
  id: string
  name: string
  path: string
}

function Card({ code }: { code: TableCode }) {
  const address = window.location.origin + code.path
  const picture = useMemo(() => renderSVG(address, { border: 1 }), [address])
  return (
    <div className="table-card">
      <strong>{code.name}</strong>
      <img src={`data:image/svg+xml,${encodeURIComponent(picture)}`} alt={t('Code of {name}', { name: code.name })} />
      <span>{t('Scan it to see the menu and order')}</span>
      <small>{shopName()}</small>
    </div>
  )
}

/** The code has the address of this page, and a phone looks for this one in itself. */
const isOnlyHere = ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)

const split = (names: string) => names.split(',').map((name) => name.trim()).filter(Boolean)

function Codes({ locationId, suggested }: { locationId: string; suggested: string }) {
  const codes = useLoad<TableCode[]>(`/table-codes?locationId=${locationId}`)
  const [names, setNames] = useState(suggested)
  const [ending, setEnding] = useState('')
  const { busy, error, run } = useAction()
  const make = (tables: string[]) => api.post('/table-codes', { locationId, names: tables })
  return (
    <>
      <form
        className="card wide no-print"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await make(split(names))
            await codes.reload()
          })
        }}
      >
        <Field label={t('Tables, with commas between them')} error={fieldError(error, 'names')}>
          <input value={names} onChange={(e) => setNames(e.target.value)} required />
        </Field>
        <p>
          <button disabled={busy}>{t('Make the missing codes')}</button>{' '}
          <button type="button" className="secondary" disabled={!codes.data?.length} onClick={() => window.print()}>
            {t('Print the codes')}
          </button>
        </p>
        {isOnlyHere && <p className="warning">{t('You opened the shop as {host}, which phones cannot reach. Open this page with the real address of the shop before you print.', { host: window.location.hostname })}</p>}
        <ErrorBox error={error ?? codes.error} />
      </form>
      {codes.data && codes.data.length > 0 && (
        <>
          <ul className="code-list no-print" aria-label={t('Tables with a code')}>
            {codes.data.map((code) => (
              <li key={code.id}>
                <a href={code.path} target="_blank" rel="noreferrer">
                  {code.name}
                </a>
                {ending === code.id ? (
                  <span className="tools">
                    {t('The printed code stops working at once.')}{' '}
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() =>
                        void run(async () => {
                          await api.post(`/table-codes/${code.id}/end`, {})
                          await make([code.name])
                          setEnding('')
                          await codes.reload()
                        })
                      }
                    >
                      {t('Make a new one')}
                    </button>
                    <button
                      type="button"
                      className="secondary"
                      disabled={busy}
                      onClick={() =>
                        void run(async () => {
                          await api.post(`/table-codes/${code.id}/end`, {})
                          setEnding('')
                          await codes.reload()
                        })
                      }
                    >
                      {t('Only end it')}
                    </button>
                    <button type="button" className="secondary" onClick={() => setEnding('')}>
                      {t('Back')}
                    </button>
                  </span>
                ) : (
                  <button type="button" className="plain" onClick={() => setEnding(code.id)}>
                    {t('Replace or end the code of {name}', { name: code.name })}
                  </button>
                )}
              </li>
            ))}
          </ul>
          <div className="table-cards">
            {codes.data.map((code) => (
              <Card key={code.id} code={code} />
            ))}
          </div>
        </>
      )}
    </>
  )
}

/** Codes that stand on the tables, so guests order with their phones (rule 5.24). */
export function TableCodesPage() {
  const locations = useLoad<Location[]>('/locations')
  const settings = useLoad<Setting[]>('/configuration/settings')
  const [locationId, setLocationId] = useState('')
  return (
    <>
      <div className="no-print">
        <h1>{t('Codes on the tables')}</h1>
        <p className="muted">{t('Guests scan the code, choose from the menu and send their order. It waits on the page “Sell” until somebody accepts it. The code is no secret: whoever has a picture of it can ask, but nobody else decides. Replace it if somebody misuses it.')}</p>
        <ErrorBox error={locations.error ?? settings.error} />
        <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} />
      </div>
      {locationId && settings.data && <Codes key={locationId} locationId={locationId} suggested={String(settings.data.find((s) => s.key === 'tables')?.value ?? '')} />}
    </>
  )
}
