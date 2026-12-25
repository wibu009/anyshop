import { useState } from 'react'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { useUser } from '../../account/user-context'
import { api, ApiError } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

interface Carrier {
  id: string
  name: string
  createdAt: string
  lastMessageAt: string | null
  canRead: boolean
  /** null for a carrier that only reports by itself. */
  provider: string | null
  environment: keyof typeof systems | null
  pickUp: string | null
  isForCheckout: boolean
  /** Why it does not talk to the shop any more. */
  problem: string | null
}

/** One that AnyShop can talk to. */
interface Known {
  key: string
  name: string
  tokenHelp: string
  codeHelp: string | null
  givesDay: boolean
}

interface PickUp {
  id: string
  name: string
  address: string
}

interface KnownCarriers {
  canKeepSecrets: boolean
  /** What customers pay if no carrier answers or goes there. */
  feeWithout: string
  environments: (keyof typeof systems)[]
  carriers: Known[]
}

const systems = { Practice: t('Practice, on this computer'), Sandbox: t('Test system of the carrier'), Live: t('Real, and the driver comes') }
const addressOf = (carrier: Carrier) => `${window.location.origin}/api/carriers/${carrier.id}/${carrier.provider ? 'events' : 'notify'}`

function ConnectForm({ known, environments, onDone }: { known: Known; environments: KnownCarriers['environments']; onDone: () => Promise<void> }) {
  const [id] = useState(() => crypto.randomUUID())
  const [environment, setEnvironment] = useState(environments.includes('Live') ? 'Live' : environments[0]!)
  const [token, setToken] = useState('')
  const [code, setCode] = useState('')
  const [places, setPlaces] = useState<PickUp[]>()
  const [pickUpId, setPickUpId] = useState('')
  const { busy, error, run, dialog } = useSensitiveAction()
  const account = { provider: known.key, environment, token, ...(code.trim() && { code }) }
  // Another key belongs to another account, with other places.
  const change = (set: (value: string) => void) => (e: { target: { value: string } }) => (set(e.target.value), setPlaces(undefined))
  return (
    <>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            if (places) {
              await api.post<void>('/carriers/connect', { id, ...account, pickUpId })
              return onDone()
            }
            const found = await api.post<PickUp[]>('/carriers/pick-ups', account)
            setPlaces(found)
            setPickUpId(found[0]?.id ?? '')
          })
        }}
      >
        <p className="muted">{say(known.tokenHelp)}</p>
        <Field label={t('Which system')} error={fieldError(error, 'environment')}>
          <select value={environment} onChange={change((value) => setEnvironment(value as typeof environment))}>
            {environments.map((e) => (
              <option key={e} value={e}>
                {systems[e]}
              </option>
            ))}
          </select>
        </Field>
        <Field label={t('Token of your account')} error={fieldError(error, 'token')}>
          <input type="password" autoComplete="off" value={token} onChange={change(setToken)} required maxLength={200} />
        </Field>
        {known.codeHelp && (
          <Field label={say(known.codeHelp)} error={fieldError(error, 'code')}>
            <input autoComplete="off" value={code} onChange={change(setCode)} maxLength={50} />
          </Field>
        )}
        {places && (
          <Field label={t('Where the driver fetches the goods')} error={fieldError(error, 'pickUpId')}>
            <select value={pickUpId} onChange={(e) => setPickUpId(e.target.value)} required>
              {places.map((p) => (
                <option key={p.id} value={p.id}>
                  {[p.name, p.address].filter(Boolean).join(', ')}
                </option>
              ))}
            </select>
          </Field>
        )}
        <button disabled={busy}>{places ? t('Connect {name}', { name: known.name }) : t('Check the token')}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}

/** A token can be over. A new one of the same account changes nothing for the parcels on the way. */
function KeyForm({ carrier, codeHelp, onDone }: { carrier: Carrier; codeHelp: string | null; onDone: () => Promise<void> }) {
  const [token, setToken] = useState('')
  const [code, setCode] = useState('')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <details open={!carrier.canRead || carrier.problem !== null}>
      <summary>{t('Enter a new token')}</summary>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>(`/carriers/${carrier.id}/key`, { token, ...(code.trim() && { code }) })
            setToken('')
            await onDone()
          })
        }}
      >
        <Field label={t('Token of your account')} error={fieldError(error, 'token')}>
          <input type="password" autoComplete="off" value={token} onChange={(e) => setToken(e.target.value)} required maxLength={200} />
        </Field>
        {codeHelp && (
          <Field label={say(codeHelp)} error={fieldError(error, 'code')}>
            <input autoComplete="off" value={code} onChange={(e) => setCode(e.target.value)} maxLength={50} />
          </Field>
        )}
        <button className="secondary" disabled={busy}>
          {t('Use this token')}
        </button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </details>
  )
}

function CarrierCard({ carrier, known, onChanged }: { carrier: Carrier; known?: Known; onChanged: () => Promise<void> }) {
  const sensitive = useSensitiveAction()
  const { busy, error, run } = useAction()
  const isOwner = useUser().isOwner
  return (
    <section className="card wide">
      <h2>{carrier.name}</h2>
      {carrier.environment && (
        <p>
          <span className="state" data-tone={carrier.environment === 'Live' ? 'good' : 'wait'}>
            {systems[carrier.environment]}
          </span>
        </p>
      )}
      {carrier.pickUp && <p>{t('The driver comes to: {place}', { place: carrier.pickUp })}</p>}
      {!carrier.canRead && <p className="warning">{carrier.provider ? t('The key of the server changed, so it cannot read the token of this carrier any more. Enter it again.') : t('The key of the server changed, so it cannot read the secret of this carrier any more. Disconnect it, and connect it again.')}</p>}
      {carrier.problem && <p className="error">{t('The carrier does not accept the token: {problem} Nobody hears where the parcels are until you enter a new one.', { problem: say(carrier.problem) })}</p>}
      {carrier.provider && (
        <label className="check">
          <input type="checkbox" checked={carrier.isForCheckout} disabled={busy || !isOwner} onChange={(e) => void run(async () => (await api.put<void>(`/carriers/${carrier.id}/checkout`, { isForCheckout: e.target.checked }), await onChanged()))} />
          {known?.givesDay ? t('Customers see its fee and its day while they order') : t('Customers see its fee while they order. The day comes from your settings, because this carrier says it only afterwards')}
        </label>
      )}
      <p className="muted">
        {carrier.provider
          ? t('AnyShop asks this carrier every 20 minutes. If you enter this address in its portal, news arrives at once:')
          : t('Messages go to')}{' '}
        <code>{addressOf(carrier)}</code>
      </p>
      <p>{carrier.lastMessageAt ? t('Last message {time}', { time: formatTime(carrier.lastMessageAt) }) : t('No message has arrived yet.')}</p>
      <ErrorBox error={error ?? sensitive.error} />
      {isOwner && carrier.provider && <KeyForm carrier={carrier} codeHelp={known?.codeHelp ?? null} onDone={onChanged} />}
      {isOwner && (
        <button
          type="button"
          className="secondary"
          disabled={sensitive.busy}
          aria-label={t('Disconnect {name}', { name: carrier.name })}
          onClick={() =>
            confirm(carrier.provider ? t('Disconnect {name}? Customers will not see its fee any more.', { name: carrier.name }) : t('Disconnect {name}? Its messages do not count any more.', { name: carrier.name })) &&
            void sensitive.run(async () => {
              try {
                await api.post<void>(`/carriers/${carrier.id}/remove`)
              } catch (e) {
                // It still has parcels of the shop. The words of the server say what that means.
                if (!(e instanceof ApiError && e.code === 'carrier_busy')) throw e
                if (!confirm(e.message)) return
                await api.post<void>(`/carriers/${carrier.id}/remove?evenWithParcels=true`)
              }
              await onChanged()
            })
          }
        >
          {t('Disconnect')}
        </button>
      )}
      {sensitive.dialog}
    </section>
  )
}

function OtherForm({ onDone }: { onDone: () => Promise<void> }) {
  const [name, setName] = useState('')
  const [secret, setSecret] = useState('')
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <details>
      <summary>{t('Another carrier, with a program in between')}</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>('/carriers', { id, name, secret })
            setId(crypto.randomUUID())
            setName('')
            setSecret('')
            await onDone()
          })
        }}
      >
        <Field label={t('Name, the same as on your shipments')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <Field label={t('Secret that signs the messages, at least 24 characters')} error={fieldError(error, 'secret')}>
          <input type="password" autoComplete="off" value={secret} onChange={(e) => setSecret(e.target.value)} required minLength={24} maxLength={200} />
        </Field>
        <p className="muted">{t('Whoever runs the software of the carrier needs the same secret and the address that appears here. The format of the messages is in docs/OPERATIONS.md.')}</p>
        <button disabled={busy}>{t('Connect the carrier')}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </details>
  )
}

/** The companies that bring the goods to the customers. */
export function CarriersPage() {
  const carriers = useLoad<Carrier[]>('/carriers')
  const known = useLoad<KnownCarriers>('/carriers/known')
  const isOwner = useUser().isOwner
  const free = known.data?.carriers.filter((k) => !carriers.data?.some((c) => c.provider === k.key)) ?? []
  return (
    <>
      <h1>{t('Carriers')}</h1>
      <p className="muted">{t('With a connected carrier, customers see its own fee and day while they order. You ask it to come with one click, print its label, and it says by itself where the parcel is. Without one, the fee and the days come from your settings, and you write the steps yourself.')}</p>
      <ErrorBox error={carriers.error ?? known.error} />
      {carriers.data?.map((carrier) => (
        <CarrierCard key={carrier.id} carrier={carrier} known={known.data?.carriers.find((k) => k.key === carrier.provider)} onChanged={carriers.reload} />
      ))}
      {known.data?.feeWithout === '0' && carriers.data?.some((c) => c.isForCheckout) && (
        <p className="warning">
          {t('If no carrier answers or goes to an address, customers pay your own delivery fee, and that is 0 now. {link}.', { link: <a href="#/settings">{t('Set a fee in the shop settings')}</a> })}
        </p>
      )}
      {known.data && !known.data.canKeepSecrets && <p className="warning">{t('The server has no key for secrets yet, so it cannot keep the token of a carrier. docs/OPERATIONS.md says how to set it.')}</p>}
      {carriers.data && known.data?.canKeepSecrets && !isOwner && free.length > 0 && <p className="muted">{t('Only the owner can connect a carrier.')}</p>}
      {carriers.data && known.data?.canKeepSecrets && isOwner && (
        <>
          <div className="columns">
            {free.map((k) => (
              <section key={k.key} className="card">
                <h2>{t('Connect {name}', { name: k.name })}</h2>
                <ConnectForm known={k} environments={known.data!.environments} onDone={carriers.reload} />
              </section>
            ))}
          </div>
          {known.data.carriers.length === 0 && <p className="muted">{t('The carriers that AnyShop knows only work in Vietnam, and this shop has another currency.')}</p>}
          <OtherForm onDone={carriers.reload} />
        </>
      )}
    </>
  )
}
