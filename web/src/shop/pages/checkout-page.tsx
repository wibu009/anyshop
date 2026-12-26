import { formatDate, formatMoney } from '../../shared/lib/format'
import { formatQuantity } from '../../shared/lib/units'
import { useCallback, useEffect, useState } from 'react'
import { Totals } from './cart-page'
import { removeOrdered, toLines, useCart } from '../cart'
import { setCode, useCode } from '../code'
import { contactKey, forgetPending, newToken, pendingOrder, sendOrder, startPayment } from '../orders'
import { Link, navigate } from '../router'
import type { Address, PaymentChoice } from '../types'
import { useAccount } from '../account'
import { useShop } from '../shop-context'
import { useQuote } from '../use-quote'
import { useTitle } from '../use-title'
import { api, ApiError } from '../../shared/api/client'
import { readStored, session, store } from '../../shared/lib/storage'
import { useAction } from '../../shared/hooks/use-action'
import { CodeField } from '../../shared/ui/code-field'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { PlaceFields, type Place } from '../../shared/ui/place-fields'
import { t } from '../../shared/i18n/t'
import { describeDays } from '../../shared/lib/journey'

const deliveryNames = { Delivery: [t('Delivery'), t('We send it to you.')], Pickup: [t('Pick up'), t('You collect it in the shop.')] } as const
const payNames = {
  OnReceipt: { Delivery: [t('Pay on delivery'), t('In cash, when you get the goods.')], Pickup: [t('Pay in the shop'), t('When you collect the goods.')] },
  BankTransfer: { Delivery: [t('Bank transfer'), t('In advance. You see the account after ordering.')], Pickup: [t('Bank transfer'), t('In advance. You see the account after ordering.')] },
  Online: { Delivery: [t('Pay online now'), t('With a card or your banking app.')], Pickup: [t('Pay online now'), t('With a card or your banking app.')] },
} as const

function Choice(props: { name: string; value: string; checked: boolean; label: string; hint: string; onChange: () => void }) {
  return (
    <label className="choice">
      <input type="radio" name={props.name} value={props.value} checked={props.checked} onChange={props.onChange} />
      <span>
        <strong>{props.label}</strong>
        <small>{props.hint}</small>
      </span>
    </label>
  )
}

const noContact = { name: '', phone: '', email: '', address: '', ward: '', province: '', note: '' }

export function CheckoutPage() {
  const { front } = useShop()
  const items = useCart()
  const [delivery, setDelivery] = useState<'Delivery' | 'Pickup'>('Delivery')
  const [payment, setPayment] = useState<PaymentChoice>('OnReceipt')
  const [contact, setContact] = useState(() => ({ ...noContact, ...readStored<typeof noContact>(session, contactKey) }))
  const [paysPart, setPaysPart] = useState(false)
  const [confirmed, setConfirmed] = useState<string[]>([])
  const [pending, setPending] = useState(pendingOrder)
  const code = useCode()
  const place = { province: contact.province, ward: contact.ward }
  const { quote, isCurrent, error: quoteError, reload } = useQuote(items, delivery, delivery === 'Delivery' ? place : undefined, code)
  const { busy, error, run, setError } = useAction()
  useTitle(t('Order'))

  const account = useAccount()
  const [remembers, setRemembers] = useState(false)
  const takeAddress = useCallback((saved: Address) => setContact((all) => ({ ...all, name: saved.name, phone: saved.phone, address: saved.street, ward: saved.ward ?? '', province: saved.province ?? '' })), [])
  // Somebody who is signed in does not type again what the shop knows. What they typed before stays.
  useEffect(() => {
    if (!account) return
    const first = account.addresses[0]
    setContact((all) => (all.name || all.phone || all.address ? all : {
      ...all, name: account.name ?? first?.name ?? '', phone: account.phone ?? first?.phone ?? '', email: all.email || account.email, address: first?.street ?? '', ward: first?.ward ?? '', province: first?.province ?? '',
    }))
  }, [account])
  const isKnownAddress = account?.addresses.some((a) => a.street === contact.address.trim() && (a.ward ?? '') === contact.ward && a.name === contact.name.trim())

  const choosePlace = useCallback((place: Place) => setContact((all) => ({ ...all, ...place })), [])

  // Someone who goes back to the cart does not have to type everything again. It is gone when the tab is closed.
  useEffect(() => store(session, contactKey, contact), [contact])

  // What the shop does not offer cannot be chosen.
  useEffect(() => {
    if (!quote) return
    if (!quote.deliveryMethods.includes(delivery) && quote.deliveryMethods[0]) setDelivery(quote.deliveryMethods[0])
    if (!quote.paymentChoices.includes(payment) && quote.paymentChoices[0]) setPayment(quote.paymentChoices[0])
  }, [quote, delivery, payment])

  const send = (body: NonNullable<typeof pending>) =>
    void run(async () => {
      try {
        const order = await sendOrder(body)
        removeOrdered(body.lines)
        store(session, contactKey, undefined)
        if (remembers && !isKnownAddress && delivery === 'Delivery') {
          const { name, phone, address, ward, province } = contact
          // The order counts. An address can be typed again.
          await api.post<void>('/web-shop/account/addresses', { id: crypto.randomUUID(), name, phone, street: address, ...(ward && { ward, province }) }).catch(() => undefined)
        }
        setCode('')
        // The order is safe now. If the gateway does not answer, its page has a button to try again.
        const page = order.online?.gateway ? await startPayment(body.trackingToken).catch(() => undefined) : undefined
        if (page) window.location.assign(page)
        else navigate(`/order#${body.trackingToken}`)
      } catch (e) {
        setPending(pendingOrder())
        // A price or the stock may have changed. The new total is on the screen before the customer tries again.
        if (e instanceof ApiError) reload()
        throw e
      }
    })

  if (pending && !busy) {
    return (
      <div className="inner simple">
        <h1>{t('Did your order arrive?')}</h1>
        <p>{t('The connection broke while you were ordering, so we do not know. Send it again: it never becomes a second order.')}</p>
        <button type="button" className="button" onClick={() => send(pending)}>
          {t('Send again')}
        </button>{' '}
        <button
          type="button"
          className="plain"
          onClick={() => {
            forgetPending(pending.id)
            setPending(undefined)
            setError(undefined)
          }}
        >
          {t('Forget it')}
        </button>
        <ErrorBox error={error} />
      </div>
    )
  }
  if (items.length === 0 && !busy) {
    return (
      <div className="inner simple">
        <h1>{t('Your cart is empty')}</h1>
        <Link className="button" href="/products">
          {t('Look around')}
        </Link>
      </div>
    )
  }

  const set = (field: keyof typeof contact) => (e: { target: { value: string } }) => setContact((all) => ({ ...all, [field]: e.target.value }))
  const toConfirm = quote?.rules.filter((rule) => rule.do === 'Confirm') ?? []
  // The last day on which the goods should come. The server refuses the order if it is a later one by now.
  const waitsFor = quote?.lines.map((line) => line.expectedOn).filter((day) => day !== null).sort().at(-1)
  const isEarly = waitsFor !== undefined
  // Whoever pays on receipt pays nothing in advance.
  const deposit = quote && quote.deposit !== '0' && payment !== 'OnReceipt' && paysPart ? quote.deposit : undefined
  const canOrder = quote && isCurrent && !quote.needsPlace && toConfirm.every((rule) => confirmed.includes(rule.key + rule.text)) && quote.problems.length === 0 && !quote.codeProblem && quote.deliveryMethods.length > 0 && quote.paymentChoices.length > 0
  return (
    <div className="inner checkout-page">
      <h1>{t('Your order')}</h1>
      <form
        className="two-columns"
        onSubmit={(e) => {
          e.preventDefault()
          if (!canOrder) return
          const body = {
            id: crypto.randomUUID(),
            trackingToken: newToken(),
            lines: toLines(items),
            delivery,
            payment,
            contact: Object.fromEntries(Object.entries(contact).filter(([key, value]) => value.trim() && (!['address', 'ward', 'province'].includes(key) || (delivery === 'Delivery' && (key === 'address' || quote.asksForPlace))))),
            expectedTotal: quote.total,
            ...(deposit && { deposit }),
            ...(waitsFor && { waitsFor }),
            ...(code && { code }),
            ...(toConfirm.length > 0 && { confirmedRules: toConfirm.map(({ key, text }) => ({ key, text })) }),
          }
          send(body)
        }}
      >
        <div>
          <fieldset>
            <legend>{t('How do you want to get it?')}</legend>
            {quote?.deliveryMethods.map((method) => (
              <Choice key={method} name="delivery" value={method} checked={delivery === method} onChange={() => setDelivery(method)} label={deliveryNames[method][0]} hint={method === 'Pickup' && quote.pickupAt ? [quote.pickupAt.name, quote.pickupAt.address].filter(Boolean).join(', ') : deliveryNames[method][1]} />
            ))}
          </fieldset>
          <fieldset>
            <legend>{t('Who are you?')}</legend>
            {delivery === 'Delivery' && account && account.addresses.length > 1 && (
              <Field label={t('One of my addresses')}>
                <select value={account.addresses.find((a) => a.street === contact.address && a.name === contact.name)?.id ?? ''} onChange={(e) => { const saved = account.addresses.find((a) => a.id === e.target.value); if (saved) takeAddress(saved) }}>
                  <option value="">{t('Another one')}</option>
                  {account.addresses.map((a) => (
                    <option key={a.id} value={a.id}>
                      {[a.name, a.street, a.ward].filter(Boolean).join(', ')}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            {account === null && front.hasAccounts && (
              <p className="muted">
                {t('You can order without an account. {link}, and you do not have to type this again.', { link: <Link href="/account">{t('Sign in')}</Link> })}
              </p>
            )}
            <Field label={t('Name')} error={fieldError(error, 'contact.name')}>
              <input value={contact.name} onChange={set('name')} autoComplete="name" required maxLength={100} />
            </Field>
            <Field label={t('Phone number')} error={fieldError(error, 'contact.phone')}>
              <input value={contact.phone} onChange={set('phone')} type="tel" autoComplete="tel" required maxLength={20} />
            </Field>
            <Field label={t('Email (optional)')} error={fieldError(error, 'contact.email')}>
              <input value={contact.email} onChange={set('email')} type="email" autoComplete="email" maxLength={254} />
            </Field>
            {delivery === 'Delivery' && (
              <>
                {quote?.asksForPlace && <PlaceFields place={place} onChange={choosePlace} error={fieldError(error, 'contact.ward')} />}
                <Field label={quote?.asksForPlace ? t('Number and street') : t('Address')} error={fieldError(error, 'contact.address')}>
                  <textarea value={contact.address} onChange={set('address')} autoComplete="street-address" required maxLength={quote?.asksForPlace ? 300 : 500} rows={quote?.asksForPlace ? 2 : 3} />
                </Field>
              </>
            )}
            {delivery === 'Delivery' && account && !isKnownAddress && account.addresses.length < 10 && (
              <label className="confirm-rule">
                <input type="checkbox" checked={remembers} onChange={(e) => setRemembers(e.target.checked)} />
                <span>{t('Remember this address in my account')}</span>
              </label>
            )}
            <Field label={t('Note for the shop (optional)')} error={fieldError(error, 'contact.note')}>
              <textarea value={contact.note} onChange={set('note')} maxLength={500} rows={2} />
            </Field>
          </fieldset>
          <fieldset>
            <legend>{t('How do you want to pay?')}</legend>
            {quote?.paymentChoices.map((choice) => (
              <Choice key={choice} name="payment" value={choice} checked={payment === choice} onChange={() => setPayment(choice)} label={payNames[choice][delivery][0]} hint={choice === 'Online' && quote.gatewayName ? t('{part} The payment runs through {gatewayName}.', { part: payNames[choice][delivery][1], gatewayName: quote.gatewayName }) : payNames[choice][delivery][1]} />
            ))}
            {quote && quote.deposit !== '0' && payment !== 'OnReceipt' && (
              <label className="confirm-rule">
                <input type="checkbox" checked={paysPart} onChange={(e) => setPaysPart(e.target.checked)} />
                <span>
                  {delivery === 'Pickup'
                    ? t('Pay only {deposit} now, and the rest when you collect the goods', { deposit: formatMoney(quote.deposit, quote.currency) })
                    : t('Pay only {deposit} now, and the rest when you get the goods', { deposit: formatMoney(quote.deposit, quote.currency) })}
                </span>
              </label>
            )}
            {isEarly && !quote?.paymentChoices.includes('OnReceipt') && <p className="muted">{t('Some of the goods are not there yet, so you pay for them in advance.')}</p>}
            {quote?.paymentChoices.length === 0 && <p className="notice">{t('The shop cannot take orders at the moment. Please contact it.')}</p>}
          </fieldset>
        </div>
        <aside className="panel">
          <ul className="short-list">
            {quote?.lines.map((line, index) => (
              <li key={index}>
                {formatQuantity(line.quantity, line.unit)} × {line.productName}
                {line.options && <span className="muted"> ({line.options})</span>}
                {line.note && <span className="muted"> “{line.note}”</span>}
                {line.expectedOn && <span className="muted"> {t('should come on {day}', { day: formatDate(line.expectedOn) })}</span>}
              </li>
            ))}
          </ul>
          {quote && !quote.needsPlace && (
            <p className="arrives" aria-busy={!isCurrent}>
              <span>{delivery === 'Pickup' ? t('Ready to be picked up') : payment === 'OnReceipt' ? t('Arrives') : t('Arrives, if you pay today')}</span>
              <strong>{describeDays(quote.arrives)}</strong>
              {quote.carrier && <span className="muted">{t('with {carrier}', { carrier: quote.carrier })}</span>}
            </p>
          )}
          {quote && <Totals quote={quote} showDelivery isPickup={delivery === 'Pickup'} />}
          <CodeField code={code} onChange={setCode} problem={quote?.codeProblem} name={quote?.rules.find((r) => r.code)?.name} />
          {quote?.problems.map((problem) => (
            <p className="notice" key={problem}>
              {problem} <Link href="/cart">{t('Change the cart')}</Link>
            </p>
          ))}
          {toConfirm.map((rule) => (
            <label className="confirm-rule" key={rule.key}>
              <input type="checkbox" checked={confirmed.includes(rule.key + rule.text)} onChange={(e) => setConfirmed((all) => (e.target.checked ? [...all, rule.key + rule.text] : all.filter((k) => k !== rule.key + rule.text)))} />
              <span>{rule.text}</span>
            </label>
          ))}
          <button className="button wide" disabled={busy || !canOrder}>
            {busy ? t('Sending…') : t('Order now')}
          </button>
          <ErrorBox error={error ?? quoteError} />
          {quoteError !== undefined && !isCurrent && (
            <button type="button" className="button second" onClick={reload}>
              {t('Try again')}
            </button>
          )}
          <p className="muted">{t('The shop only uses your details for this order.')}</p>
        </aside>
      </form>
    </div>
  )
}
