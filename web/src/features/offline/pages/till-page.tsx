import { useState } from 'react'
import { OfflineSell } from '../offline-sell'
import { removeSale, writeState } from '../till-store'
import { canSellOffline, useTill } from '../use-till'
import { useUser } from '../../account/user-context'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

/** The sales that only this browser has. */
export function WaitingSales() {
  const { sales, isSending, isConnected, isSignedOut, send, load } = useTill()
  const { error, run } = useAction()
  if (sales.length === 0) return null
  return (
    <section className="no-print">
      <h2>Not sent yet</h2>
      <p className="muted">Only this browser has these sales. Do not clear its data before they are sent. They are sent by themselves once there is a connection.</p>
      <ul>
        {sales.map((waiting) => {
          const { sale, receipt, problem } = waiting
          return (
          <li key={sale.id}>
            {sale.number}, {formatMoney(sale.total, receipt.currency)}, {formatTime(sale.soldAt)}
            {problem && (
              <div className="error" role="alert">
                The server did not take it: {problem}{' '}
                <button
                  type="button"
                  className="plain"
                  onClick={() => confirm(`Forget the sale ${sale.number}? It will be nowhere any more.`) && void run(async () => (await removeSale(waiting), await load()))}
                >
                  Forget it
                </button>
              </div>
            )}
          </li>
          )
        })}
      </ul>
      {isConnected && isSignedOut && <p className="warning">Your session has ended. Sign in again, and they are sent.</p>}
      <button type="button" className="secondary" disabled={isSending || !isConnected || isSignedOut} onClick={() => void run(send)}>
        {isSending ? 'Sending…' : 'Send now'}
      </button>
      <ErrorBox error={error} />
    </section>
  )
}

function SetUp() {
  const { till, load, refresh } = useTill()
  const locations = useLoad<Location[]>('/locations')
  const [locationId, setLocationId] = useState('')
  const [name, setName] = useState(till?.name ?? '')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          // A blocked till never works again. Any other keeps its ID, so its waiting sales still belong to it.
          const id = till && till.status !== 'Blocked' ? till.id : crypto.randomUUID()
          await api.post<void>('/offline-tills', { id, locationId, name })
          await writeState('till', { id, name, status: 'Waiting' })
          await load()
          await refresh()
        })
      }}
    >
      <h2>Use this browser as a till without a connection</h2>
      <p className="muted">
        The owner has to allow it once. After that, this browser saves the prices, and you can go on selling for cash when the internet is gone.
      </p>
      <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} />
      <Field label="Name of the till" error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} placeholder="Front desk" required maxLength={50} />
      </Field>
      <button disabled={busy}>Ask the owner</button>
      <ErrorBox error={error ?? locations.error} />
    </form>
  )
}

/** Sets this browser up, and sells with it when the connection is gone. */
/** @param onLeave Only if the application was opened without a connection. */
export function TillPage({ onLeave }: { onLeave?: () => void }) {
  const state = useTill()
  const user = useUser()
  const { till, remembered, isLoaded, isConnected, refresh } = state
  const { busy, error, run } = useAction()
  const [isSelling, setIsSelling] = useState(!isConnected)
  const [hasShown, setHasShown] = useState(false)
  // It stays, so a cart does not disappear in the moment when the connection comes back.
  if (!isConnected && !isSelling) setIsSelling(true)
  if (!isLoaded) return <p>Loading…</p>
  // It also stays when the prices get too old, so the last receipt and the cart do not disappear.
  if (remembered && (canSellOffline(state) || hasShown) && isSelling) {
    if (!hasShown) setHasShown(true)
    return (
      <>
        <OfflineSell remembered={remembered} onLeave={onLeave} />
        <WaitingSales />
      </>
    )
  }
  return (
    <>
      <h1>Till without a connection</h1>
      <WaitingSales />
      {till?.status === 'Waiting' && (
        <div className="warning" role="status">
          <p>
            The owner has not allowed “{till.name}” yet. They do it on the page “Offline sales”.{user.isOwner && user.type === 'Human' && <> <a href="#/offline-sales">Open it</a></>}
          </p>
          <button type="button" className="secondary" disabled={busy} onClick={() => void run(refresh)}>
            Look again
          </button>
        </div>
      )}
      {till?.status === 'Blocked' && <p className="error">The owner has blocked this till. What it still sends has to be looked at first. You can set it up as a new one.</p>}
      {till?.status === 'Unknown' && <p className="warning">The server does not know this till any more. Ask the owner again.</p>}
      {till?.status === 'Allowed' && remembered && (
        <section className="card">
          <p>
            <span className="state" data-tone="good">
              Ready
            </span>{' '}
            {till.name}
          </p>
          <dl>
            <dt>Prices from</dt>
            <dd>{formatTime(remembered.list.at)}</dd>
            <dt>Works without a connection until</dt>
            <dd>{formatTime(remembered.list.goodUntil)}</dd>
            <dt>Products</dt>
            <dd>{remembered.list.items.length}</dd>
          </dl>
          <p className="muted">The prices are saved again every few minutes. When the connection is gone, open this page and sell. Signing out also removes the saved prices, but never a sale that is not sent.</p>
          <button type="button" className="secondary" disabled={busy} onClick={() => void run(refresh)}>
            Save the prices now
          </button>{' '}
          <button type="button" className="secondary" onClick={() => setIsSelling(true)}>
            Sell this way now
          </button>
        </section>
      )}
      <ErrorBox error={error} />
      {isConnected && (!till || till.status === 'Blocked' || till.status === 'Unknown') && <SetUp key={till?.status} />}
      {!isConnected && !canSellOffline(state) && <p className="warning">There is no connection, and this browser has no prices that are new enough to sell with.</p>}
    </>
  )
}
