import { useEffect, useRef, useState } from 'react'
import { marketplaceReturn } from '../marketplace-return'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { can, useUser } from '../../account/user-context'
import { useCatalog, type CatalogItem } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import type { Decimal } from '../../../shared/api/types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const systems = { Practice: t('Practice, on this computer'), Sandbox: t('Test system of the marketplace'), Live: t('Real, with real customers') }

interface Known {
  key: string
  name: string
  appHelp: string
  serviceHelp: string | null
}

interface Connected {
  id: string
  provider: string
  name: string
  environment: keyof typeof systems
  keepBack: Decimal
  needsConsent: boolean
  /** It worked at least once. */
  isOpen: boolean
  problem: string | null
  lastContactAt: string | null
  listings: number
  unlinked: number
  refused: number
  toHelp: { number: string; problem: string; orderId: string | null; isStuck: boolean; createdAt: string }[]
}

interface Marketplaces {
  canKeepSecrets: boolean
  environments: (keyof typeof systems)[]
  known: Known[]
  connected: Connected[]
}

interface Listing {
  id: string
  title: string
  sku: string | null
  variantId: string | null
  isChosen: boolean
  sentStock: Decimal | null
  sentAt: string | null
  problem: string | null
}

function ConnectForm({ known, environments }: { known: Known; environments: Marketplaces['environments'] }) {
  const [id, setId] = useState(() => crypto.randomUUID())
  const [environment, setEnvironment] = useState(environments.includes('Live') ? 'Live' : environments[0]!)
  const [appId, setAppId] = useState('')
  const [serviceId, setServiceId] = useState('')
  const [appSecret, setAppSecret] = useState('')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <section className="card">
      <h2>{t('Connect {name}', { name: known.name })}</h2>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const page = await api.post<string>('/marketplaces', { id, provider: known.key, environment, appId, appSecret, ...(known.serviceHelp && { serviceId }) })
            // Whoever comes back without agreeing starts again with a new one.
            setId(crypto.randomUUID())
            window.location.assign(page)
          })
        }}
      >
        <p className="muted">{say(known.appHelp)}</p>
        <Field label={t('Which system')} error={fieldError(error, 'environment')}>
          <select value={environment} onChange={(e) => setEnvironment(e.target.value as typeof environment)}>
            {environments.map((e) => (
              <option key={e} value={e}>
                {systems[e]}
              </option>
            ))}
          </select>
        </Field>
        <Field label={t('Number of the app')} error={fieldError(error, 'appId')}>
          <input autoComplete="off" value={appId} onChange={(e) => setAppId(e.target.value)} required maxLength={50} />
        </Field>
        {known.serviceHelp && (
          <Field label={say(known.serviceHelp)} error={fieldError(error, 'serviceId')}>
            <input autoComplete="off" value={serviceId} onChange={(e) => setServiceId(e.target.value)} required maxLength={50} />
          </Field>
        )}
        <Field label={t('Key of the app')} error={fieldError(error, 'appSecret')}>
          <input type="password" autoComplete="off" value={appSecret} onChange={(e) => setAppSecret(e.target.value)} required maxLength={200} />
        </Field>
        <button disabled={busy}>{t('Go to {name} and agree', { name: known.name })}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </section>
  )
}

function LinkRow({ shop, listing, items, onChanged }: { shop: Connected; listing: Listing; items: CatalogItem[]; onChanged: () => Promise<void> }) {
  const mayLink = can(useUser(), 'ManageProducts')
  const linked = items.find((i) => i.id === listing.variantId)
  const [text, setText] = useState('')
  const { busy, error, run } = useAction()
  const words = text.toLowerCase().split(/\s+/).filter(Boolean)
  const found = words.length === 0 ? [] : items.filter((i) => words.every((word) => `${i.name} ${i.sku}`.toLowerCase().includes(word))).slice(0, 8)
  const link = (variantId?: string) => void run(async () => (await api.put<void>(`/marketplaces/${shop.id}/listings/${listing.id}`, { ...(variantId && { variantId }) }), setText(''), onChanged()))
  return (
    <tr>
      <td>
        {listing.title}
        <div className="muted">{listing.sku ?? t('no SKU')}</div>
      </td>
      <td>
        {linked ? `${linked.name} (${linked.sku})` : listing.isChosen ? <span className="muted">{t('Not sold here')}</span> : <span className="state" data-tone="wait">{t('Nobody knows yet')}</span>}
        {mayLink && (
          <details>
            <summary>{t('Change')}</summary>
            <input type="search" value={text} onChange={(e) => setText(e.target.value)} aria-label={t('Which product is {title}?', { title: listing.title })} placeholder={t('Name or SKU')} />
            {found.map((item) => (
              <p key={item.id}>
                <button type="button" className="secondary" disabled={busy} onClick={() => link(item.id)}>
                  {item.name} ({item.sku})
                </button>
              </p>
            ))}
            <p>
              <button type="button" className="secondary" disabled={busy} onClick={() => link()}>
                {t('It is not sold here')}
              </button>
            </p>
            <ErrorBox error={error} />
          </details>
        )}
      </td>
      <td className="number">{listing.sentStock === null ? '—' : formatNumber(listing.sentStock)}</td>
      <td>{listing.problem ? <span className="error">{say(listing.problem)}</span> : listing.sentAt && formatTime(listing.sentAt)}</td>
    </tr>
  )
}

function Listings({ shop, onChanged }: { shop: Connected; onChanged: () => Promise<void> }) {
  const [show, setShow] = useState(shop.unlinked > 0 ? 'unlinked' : shop.refused > 0 ? 'refused' : '')
  const [search, setSearch] = useState('')
  const [asked, setAsked] = useState('')
  const catalog = useCatalog()
  const { data, error, reload } = useLoad<Listing[]>(`/marketplaces/${shop.id}/listings?show=${show}&search=${encodeURIComponent(asked)}`)
  useEffect(() => {
    const timer = setTimeout(() => setAsked(search), 300)
    return () => clearTimeout(timer)
  }, [search])
  return (
    <>
      <div className="row">
        <Field label={t('Show')}>
          <select value={show} onChange={(e) => setShow(e.target.value)}>
            <option value="unlinked">{t('What nobody knows yet')}</option>
            <option value="refused">{t('Whose stock was refused')}</option>
            <option value="">{t('Everything')}</option>
          </select>
        </Field>
        <Field label={t('Find a listing')}>
          <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
        </Field>
      </div>
      <ErrorBox error={error ?? catalog.error} />
      {data?.length === 0 && <p>{t('Nothing here.')}</p>}
      {data && data.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('At the marketplace')}</th>
                <th>{t('In this shop')}</th>
                <th className="number">{t('Stock there')}</th>
                <th>{t('Last sent')}</th>
              </tr>
            </thead>
            <tbody>
              {data.map((listing) => (
                <LinkRow key={listing.id} shop={shop} listing={listing} items={catalog.forSale} onChanged={async () => void (await Promise.all([reload(), onChanged()]))} />
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data?.length === 200 && <p className="muted">{t('These are the first 200. Type a few letters to find another one.')}</p>}
    </>
  )
}

function ShopCard({ shop, provider, onChanged }: { shop: Connected; provider: string; onChanged: () => Promise<void> }) {
  const user = useUser()
  const [keepBack, setKeepBack] = useState(shop.keepBack)
  const [isShowing, setIsShowing] = useState(false)
  const { busy, error, run } = useAction()
  const sensitive = useSensitiveAction()
  return (
    <section className="card wide" aria-label={shop.name}>
      <h2>{shop.name === provider ? provider : `${provider}: ${shop.name}`}</h2>
      <p>
        <span className="state" data-tone={shop.needsConsent || shop.problem ? 'bad' : shop.environment === 'Live' ? 'good' : 'wait'}>
          {systems[shop.environment]}
        </span>{' '}
        <span className="muted">{shop.lastContactAt ? t('Last contact {time}', { time: formatTime(shop.lastContactAt) }) : t('No contact yet.')}</span>
      </p>
      {shop.problem && <p className="error">{say(shop.problem)}</p>}
      {shop.needsConsent && (
        <p className="warning">
          {shop.isOpen ? t('The marketplace does not accept this shop any more. Until the owner agrees again, no order arrives and the stock there is not right.') : t('The owner has not agreed at the marketplace yet.')}{' '}
          {user.isOwner && (
            <button type="button" disabled={sensitive.busy} onClick={() => void sensitive.run(async () => window.location.assign(await api.post<string>(`/marketplaces/${shop.id}/consent`)))}>
              {t('Agree now')}
            </button>
          )}
        </p>
      )}
      {shop.toHelp.length > 0 && (
        <>
          <h3>{t('These orders need you')}</h3>
          <ul>
            {shop.toHelp.map((order) => (
              <li key={order.number}>
                {order.orderId ? <a href={`#/orders/${order.orderId}`}>{order.number}</a> : <strong>{order.number}</strong>}: {say(order.problem)}{' '}
                {can(user, 'ManageOnlineOrders') && !(order.isStuck && order.orderId) && (
                  <button
                    type="button"
                    className="secondary"
                    disabled={busy}
                    aria-label={order.isStuck ? t('Leave order {number} out', { number: order.number }) : t('I have read the notice about {number}', { number: order.number })}
                    onClick={() =>
                      (!order.isStuck || confirm(t('Leave this order out? It never becomes an order of this shop, so handle its goods and its money yourself.'))) &&
                      void run(async () => (await api.post<void>(`/marketplaces/${shop.id}/orders/${encodeURIComponent(order.number)}/dismiss`), onChanged()))
                    }
                  >
                    {order.isStuck ? t('Leave it out') : t('Done')}
                  </button>
                )}
              </li>
            ))}
          </ul>
        </>
      )}
      {shop.isOpen && (
        <>
          <p>
            {t('{listings} listings, {unlinked} of them unknown here.', { listings: shop.listings, unlinked: shop.unlinked })}{' '}
            <button type="button" className="secondary" onClick={() => setIsShowing((is) => !is)}>
              {isShowing ? t('Hide the listings') : t('Show the listings')}
            </button>{' '}
            <button type="button" className="secondary" disabled={busy} onClick={() => void run(async () => (await api.post<void>(`/marketplaces/${shop.id}/read-again`), onChanged()))}>
              {t('Ask again now')}
            </button>
          </p>
          {isShowing && <Listings shop={shop} onChanged={onChanged} />}
          {can(user, 'ManageProducts') && (
            <form
              className="row"
              onSubmit={(e) => {
                e.preventDefault()
                void run(async () => (await api.put<void>(`/marketplaces/${shop.id}/keep-back`, { keepBack }), onChanged()))
              }}
            >
              <Field label={t('Pieces of every product that are never offered there')} error={fieldError(error, 'keepBack')}>
                <input type="number" min={0} max={1000} value={keepBack} onChange={(e) => setKeepBack(e.target.value)} required />
              </Field>
              <button className="secondary" disabled={busy}>
                {t('Save')}
              </button>
            </form>
          )}
          <p className="muted">{t('Both shops can sell the last piece in the same minute. With one or two pieces kept back, that hardly ever happens.')}</p>
        </>
      )}
      <ErrorBox error={error ?? sensitive.error} />
      {user.isOwner && (
        <button
          type="button"
          className="secondary"
          disabled={sensitive.busy}
          onClick={() => confirm(t('Disconnect {name}? Its orders do not arrive any more, and you finish the open ones by hand.', { name: shop.name })) && void sensitive.run(async () => (await api.post<void>(`/marketplaces/${shop.id}/remove`), onChanged()))}
        >
          {t('Disconnect')}
        </button>
      )}
      {sensitive.dialog}
    </section>
  )
}

/** Shops at Shopee and TikTok Shop, which sell the same pieces as this one. */
export function MarketplacesPage() {
  const { data, error, reload } = useLoad<Marketplaces>('/marketplaces')
  const isOwner = useUser().isOwner
  const opening = useAction()
  const isOpened = useRef(false)
  const { run } = opening
  useEffect(() => {
    // The code works once, and React may do this twice.
    if (!marketplaceReturn || isOpened.current) return
    isOpened.current = true
    const { id, ...body } = marketplaceReturn
    void run(async () => (await api.post<void>(`/marketplaces/${id}/open`, body), reload()))
  }, [run, reload])
  // The first answers of a new connection come within seconds.
  useEffect(() => {
    const timer = setInterval(() => void reload(), 10_000)
    return () => clearInterval(timer)
  }, [reload])
  const free = data?.known.filter((k) => !data.connected.some((c) => c.provider === k.key && (c.isOpen || !c.needsConsent))) ?? []
  return (
    <>
      <h1>{t('Marketplaces')}</h1>
      <p className="muted">
        {t('A shop at a marketplace sells the same pieces as this one. What you sell here is gone there within a minute, and orders from there appear under "Online orders" by themselves. You pack them and print the label at the marketplace. Prices and descriptions stay as they are there.')}
      </p>
      <ErrorBox error={opening.error ?? error} />
      {data?.connected.map((shop) => <ShopCard key={shop.id} shop={shop} provider={data.known.find((k) => k.key === shop.provider)?.name ?? shop.provider} onChanged={reload} />)}
      {data && !data.canKeepSecrets && <p className="warning">{t('The server has no key for secrets yet, so it cannot keep the key of a marketplace. docs/OPERATIONS.md says how to set it.')}</p>}
      {data?.canKeepSecrets && !isOwner && free.length > 0 && <p className="muted">{t('Only the owner can connect a marketplace.')}</p>}
      {data?.canKeepSecrets && isOwner && (
        <div className="columns">
          {free.map((known) => (
            <ConnectForm key={known.key} known={known} environments={data.environments} />
          ))}
        </div>
      )}
    </>
  )
}
