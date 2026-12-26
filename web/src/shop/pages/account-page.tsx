import { useEffect, useState } from 'react'
import { leaveNothing, loadAccount, signOut, useAccount } from '../account'
import { knownOrders, newToken } from '../orders'
import { Link, navigate } from '../router'
import type { Account, Address } from '../types'
import { useTitle } from '../use-title'
import { api, ApiError } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { language } from '../../shared/i18n/language'
import { formatMoney, formatNumber, formatTime, shopCurrency } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { PlaceFields } from '../../shared/ui/place-fields'
import { t } from '../../shared/i18n/t'

const statusNames: Record<string, string> = { Confirmed: t('In progress'), Completed: t('Done'), Cancelled: t('Cancelled') }

function SignIn() {
  const [email, setEmail] = useState('')
  const [isSent, setIsSent] = useState(false)
  const [code, setCode] = useState('')
  const { busy, error, run, setError } = useAction()
  return (
    <div className="inner simple">
      <h1>{t('Sign in')}</h1>
      <p>{t('No password: the shop sends you a code. With an account you find your orders, addresses and wish list again.')}</p>
      <form
        className="panel"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            if (!isSent) {
              await api.post<void>('/web-shop/account/code', { email, isVietnamese: language === 'vi' })
              setIsSent(true)
              return
            }
            await api.post<void>('/web-shop/account/sign-in', { email, code })
            await loadAccount()
          })
        }}
      >
        <Field label={t('Your email address')} error={fieldError(error, 'email')}>
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required maxLength={254} autoComplete="email" readOnly={isSent} />
        </Field>
        {isSent && (
          <>
            <p role="status">{t('If the address is right, a code is on its way to {email}. It works for ten minutes.', { email })}</p>
            <Field label={t('The code from the message')} error={fieldError(error, 'code')}>
              <input value={code} onChange={(e) => setCode(e.target.value)} required maxLength={12} inputMode="numeric" autoComplete="one-time-code" autoFocus />
            </Field>
          </>
        )}
        <button className="button" disabled={busy}>
          {isSent ? t('Sign in') : t('Send me a code')}
        </button>{' '}
        {isSent && (
          <button type="button" className="plain" onClick={() => (setIsSent(false), setCode(''), setError(undefined))}>
            {t('Another address, or a new code')}
          </button>
        )}
        <ErrorBox error={error} />
      </form>
      <p>
        <Link href="/track">{t('Find an order without an account')}</Link>
      </p>
    </div>
  )
}

const noAddress = { name: '', phone: '', street: '', ward: '', province: '' }

function AddressForm({ initial, onDone }: { initial?: Address; onDone: () => Promise<void> }) {
  const [address, setAddress] = useState(() => (initial ? { ...noAddress, ...initial, ward: initial.ward ?? '', province: initial.province ?? '' } : noAddress))
  const [id] = useState(() => initial?.id ?? crypto.randomUUID())
  const { busy, error, run } = useAction()
  const set = (field: keyof typeof noAddress) => (e: { target: { value: string } }) => setAddress((all) => ({ ...all, [field]: e.target.value }))
  return (
    <form
      className="panel"
      aria-label={t('Address')}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          const { ward, province, name, phone, street } = address
          await api.post<void>('/web-shop/account/addresses', { id, name, phone, street, ...(ward && { ward, province }) })
          await onDone()
        })
      }}
    >
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={address.name} onChange={set('name')} required maxLength={100} autoComplete="name" />
      </Field>
      <Field label={t('Phone number')} error={fieldError(error, 'phone')}>
        <input type="tel" value={address.phone} onChange={set('phone')} required maxLength={20} autoComplete="tel" />
      </Field>
      <PlaceFields place={{ province: address.province, ward: address.ward }} onChange={(place) => setAddress((all) => ({ ...all, ...place }))} error={fieldError(error, 'ward')} />
      <Field label={t('Number and street')} error={fieldError(error, 'street')}>
        <input value={address.street} onChange={set('street')} required maxLength={300} autoComplete="street-address" />
      </Field>
      <button className="button" disabled={busy}>
        {t('Save the address')}
      </button>
      <ErrorBox error={error} />
    </form>
  )
}

function Addresses({ account, refresh }: { account: Account; refresh: () => Promise<void> }) {
  const [editing, setEditing] = useState<string>()
  const { busy, error, run } = useAction()
  const done = async () => {
    await refresh()
    setEditing(undefined)
  }
  return (
    <section>
      <h2>{t('My addresses')}</h2>
      <ul className="account-list">
        {account.addresses.map((address) => (
          <li key={address.id}>
            {editing === address.id ? (
              <AddressForm initial={address} onDone={done} />
            ) : (
              <>
                <strong>{address.name}</strong>, {address.phone}
                <br />
                {[address.street, address.ward, address.province].filter(Boolean).join(', ')}{' '}
                <button type="button" className="plain" onClick={() => setEditing(address.id)}>
                  {t('Change')}
                </button>{' '}
                <button type="button" className="plain" disabled={busy} onClick={() => void run(async () => (await api.post<void>('/web-shop/account/addresses/remove', { id: address.id }), refresh()))}>
                  {t('Remove')}
                </button>
              </>
            )}
          </li>
        ))}
      </ul>
      <ErrorBox error={error} />
      {editing === 'new' ? <AddressForm onDone={done} /> : <button type="button" className="plain" onClick={() => setEditing('new')}>{t('Add an address')}</button>}
    </section>
  )
}

function Orders({ account, refresh }: { account: Account; refresh: () => Promise<void> }) {
  const { busy, error, run } = useAction()
  // Somebody else may have ordered with this device, so the person says which ones are theirs.
  const others = knownOrders().filter((known) => !known.isFound && !known.isMine && !account.orders.some((o) => o.number === known.number))
  return (
    <section>
      <h2>{t('My orders')}</h2>
      {account.orders.length === 0 && <p>{t('You have not ordered anything yet.')}</p>}
      <ul className="account-list">
        {account.orders.map((order) => (
          <li key={order.number}>
            <strong>{order.number}</strong> <span className="muted">{formatTime(order.createdAt)}</span>
            <br />
            {order.goods.join(', ')}
            <br />
            {formatMoney(order.total, order.currency)}, {order.isOnline ? (statusNames[order.status] ?? order.status) : t('bought in the shop')}{' '}
            {order.isOnline && (
              <button
                type="button"
                className="plain"
                disabled={busy}
                aria-label={t('Open order {number}', { number: order.number })}
                onClick={() =>
                  void run(async () => {
                    // Another device of the same person may have replaced the link of this one.
                    const trackingToken = knownOrders().find((o) => o.number === order.number)?.token ?? newToken()
                    await api.post<void>('/web-shop/account/open', { number: order.number, trackingToken })
                    navigate(`/order#${trackingToken}`)
                  })
                }
              >
                {t('Open')}
              </button>
            )}
          </li>
        ))}
      </ul>
      {others.length > 0 && (
        <>
          <h3>{t('Ordered with this device before')}</h3>
          <ul className="account-list">
            {others.map((order) => (
              <li key={order.token}>
                <Link href={`/order#${order.token}`}>{order.number}</Link> <span className="muted">{formatTime(order.placedAt)}</span>{' '}
                <button type="button" className="plain" disabled={busy} aria-label={t('Put order {number} into my account', { number: order.number })} onClick={() => void run(async () => (await api.post<void>('/web-shop/account/claim', { token: order.token }), refresh()))}>
                  {t('Put it into my account')}
                </button>
              </li>
            ))}
          </ul>
        </>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

/** The person at the counter and this account become one when somebody of the shop types the code. */
function Card({ account }: { account: Account }) {
  const [code, setCode] = useState<string>()
  const { busy, error, run } = useAction()
  const { customer } = account
  if (customer)
    return (
      <section className="panel">
        <h2>{t('In the shop')}</h2>
        {customer.group && <p>{t('You pay the prices of {group}. The cart shows them.', { group: customer.group })}</p>}
        {(customer.pointWorth !== '0' || customer.points !== 0) && <p>{t('You have {points} points. Use them at the counter.', { points: formatNumber(String(customer.points)) })}</p>}
        {customer.due !== '0' && <p>{t('You still have to pay {due}.', { due: formatMoney(customer.due, shopCurrency()) })}</p>}
        <p className="muted">{t('What you buy at the counter shows up here if you say who you are.')}</p>
      </section>
    )
  return (
    <section className="panel">
      <h2>{t('Do you also buy at the counter?')}</h2>
      <p>{t('Show a code there once. Then your purchases, points and prices are here too.')}</p>
      {code ? (
        <p className="connect-code" role="status">
          {code.slice(0, 4)} {code.slice(4)}
        </p>
      ) : (
        <button type="button" className="button" disabled={busy} onClick={() => void run(async () => setCode(await api.post<string>('/web-shop/account/card', {})))}>
          {t('Show a code')}
        </button>
      )}
      {code && <p className="muted">{t('It works for ten minutes and once.')}</p>}
      <ErrorBox error={error} />
    </section>
  )
}

function Profile({ account, refresh }: { account: Account; refresh: () => Promise<void> }) {
  const [name, setName] = useState(account.name ?? '')
  const [phone, setPhone] = useState(account.phone ?? '')
  const [isSaved, setIsSaved] = useState(false)
  const { busy, error, run } = useAction()
  return (
    <section>
      <h2>{t('About me')}</h2>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>('/web-shop/account/profile', { name, phone })
            await refresh()
            setIsSaved(true)
          })
        }}
      >
        <Field label={t('Name')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => (setIsSaved(false), setName(e.target.value))} maxLength={100} autoComplete="name" />
        </Field>
        <Field label={t('Phone number')} error={fieldError(error, 'phone')}>
          <input type="tel" value={phone} onChange={(e) => (setIsSaved(false), setPhone(e.target.value))} maxLength={20} autoComplete="tel" />
        </Field>
        <button className="button" disabled={busy}>
          {t('Save')}
        </button>{' '}
        {isSaved && <span role="status">{t('Saved.')}</span>}
        <ErrorBox error={error} />
      </form>
    </section>
  )
}

export function AccountPage() {
  const account = useAccount()
  const { busy, error, run } = useAction()
  useTitle(t('My account'))
  const [loadError, setLoadError] = useState<unknown>()
  const load = () => {
    setLoadError(undefined)
    loadAccount().catch(setLoadError)
  }
  // Something may have changed at the counter.
  useEffect(load, [])
  if (account === undefined)
    return loadError ? (
      <div className="inner simple">
        <ErrorBox error={loadError} />
        <button type="button" className="button" onClick={load}>
          {t('Try again')}
        </button>
      </div>
    ) : (
      <div className="loading" aria-busy="true" />
    )
  if (account === null) return <SignIn />
  const refresh = () => loadAccount()
  return (
    <div className="inner account-page">
      <p className="eyebrow">{account.email}</p>
      <h1>{account.name ? t('Hello, {name}', { name: account.name }) : t('My account')}</h1>
      <p>
        <Link href="/wishes">{t('Wish list')}</Link>{' '}
        <button type="button" className="plain" disabled={busy} onClick={() => void run(() => signOut(false))}>
          {t('Sign out')}
        </button>
        <button type="button" className="plain" disabled={busy} onClick={() => confirm(t('Sign out on all your devices?')) && void run(() => signOut(true))}>
          {t('Sign out everywhere')}
        </button>
      </p>
      <ErrorBox error={error} />
      <div className="two-columns">
        <div>
          <Orders account={account} refresh={refresh} />
          <Addresses account={account} refresh={refresh} />
        </div>
        <aside>
          <Card account={account} />
          <Profile account={account} refresh={refresh} />
          <details>
            <summary>{t('Delete my account')}</summary>
            <p className="muted">{t('Your address, wish list and sign-in go away. The shop keeps its orders. Ask it if it should remove your name from them too.')}</p>
            <button
              type="button"
              className="plain"
              disabled={busy}
              onClick={() =>
                confirm(t('Delete the account? This cannot be undone.')) &&
                void run(async () => {
                  try {
                    await api.post<void>('/web-shop/account/remove', {})
                  } catch (e) {
                    if (!(e instanceof ApiError && e.status === 409)) throw e
                  }
                  leaveNothing()
                })
              }
            >
              {t('Delete it')}
            </button>
          </details>
        </aside>
      </div>
    </div>
  )
}
