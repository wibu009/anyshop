import { isDivided, readQuantity } from '../../../shared/lib/units'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { sourceNames } from '../sources'
import type { PaymentChoice } from '../types'
import { Sign } from '../../../admin/sign'
import { useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import { takesNote } from '../../orders/cart-editor'
import { ProductTiles } from '../../orders/product-tiles'
import { keepEnter } from '../../orders/scanner'
import type { AppliedRule, Order } from '../../orders/types'
import { isAllowed, SaleRules, useConfirmations, type ConfirmedRule } from '../../orders/sale-rules'
import { api } from '../../../shared/api/client'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { useUnsavedWarning } from '../../../shared/hooks/use-unsaved-warning'
import { readDiscount, type Discount } from '../../../shared/lib/discount'
import { formatMoney, formatTime, formatDate } from '../../../shared/lib/format'
import { describeDays } from '../../../shared/lib/journey'
import { newToken } from '../../../shared/lib/token'
import { CodeField } from '../../../shared/ui/code-field'
import { ErrorBox } from '../../../shared/ui/error-box'
import { ExtrasFields } from '../../../shared/ui/extras-fields'
import { Field, fieldError } from '../../../shared/ui/field'
import { PlaceFields, type Place } from '../../../shared/ui/place-fields'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

interface Line {
  variantId: string
  quantity: string
  extras?: string[]
  note?: string
}

interface Quote {
  currency: string
  lines: { variantId: string; unitPrice: string; lineTotal: string; expectedOn: string | null }[]
  goodsTotal: string
  deliveryFee: string
  total: string
  paymentChoices: PaymentChoice[]
  problems: string[]
  rules: AppliedRule[]
  codeProblem: string | null
  arrives: { from: string; until: string }
  asksForPlace: boolean
  needsPlace: boolean
  carrier?: string
}

interface OrderBody {
  trackingToken: string
  lines: Line[]
  delivery: 'Delivery' | 'Pickup'
  payment: PaymentChoice
  source: string
  contact: Record<string, string>
  expectedTotal: string
  discount?: Discount
  discountReason?: string
  deposit?: string
  /** The last day that the page shows for goods that are not there yet. */
  waitsFor?: string
  confirmedRules?: ConfirmedRule[]
  code?: string
}

const payNames: Record<PaymentChoice, string> = { OnReceipt: t('When the customer gets the goods'), BankTransfer: t('Bank transfer in advance'), Online: t('Online, with the link') }
/** The buttons only know whole pieces. */
const isWhole = (line: Line) => /^\d{1,6}$/.test(line.quantity)
const noContact = { name: '', phone: '', email: '', address: '', ward: '', province: '', note: '' }

interface Taken {
  order: Order
  token: string
}

/** Somebody may leave the page while the order is on its way. The link is still here when they come back, but never on the disk. */
let last: (Taken & { userId: string }) | undefined

/** The link is only known now, because the server keeps nothing but its hash. */
function TakenNotice({ order, token, onClose }: Taken & { onClose: () => void }) {
  const [isCopied, setIsCopied] = useState(false)
  const link = `${window.location.origin}/order#${token}`
  const payBefore = order.online?.payBefore
  return (
    <div className="success" role="status">
      <p>{t('Order {link} is saved, and its goods are kept.', { link: <a href={`#/orders/${order.id}`}>{order.number}</a> })}</p>
      {payBefore && <p>{t('The goods are kept until {time}. Without the money, the order ends then.', { time: formatTime(payBefore) })}</p>}
        <Field label={t('Send this link to the customer. With it, they follow the order and pay for it.')}>
          <input readOnly value={link} onFocus={(e) => e.target.select()} />
        </Field>
        <button type="button" className="secondary" onClick={() => void navigator.clipboard?.writeText(link).then(() => setIsCopied(true))}>
          {isCopied ? t('Copied') : t('Copy the link')}
        </button>
        <p className="muted">{t('Copy it now. It is not shown again.')}</p>
        <button type="button" className="plain" onClick={onClose}>
            {t('Close')}
          </button>
    </div>
  )
}

export function NewOrderPage() {
  const user = useUser()
  const catalog = useCatalog()
  const order = useSafeSubmit<OrderBody, Order>('online-order', '/online-orders', { isPersonal: true })
  const [lines, setLines] = useState<Line[]>([])
  const [delivery, setDelivery] = useState<'Delivery' | 'Pickup'>('Delivery')
  const [payment, setPayment] = useState<PaymentChoice>('OnReceipt')
  const [source, setSource] = useState('')
  const [contact, setContact] = useState(noContact)
  const [discount, setDiscount] = useState('')
  const [reason, setReason] = useState('')
  const [deposit, setDeposit] = useState('')
  const [code, setCode] = useState('')
  const [quote, setQuote] = useState<Quote>()
  const [quoteError, setQuoteError] = useState<unknown>()
  const [taken, setTaken] = useState<Taken | undefined>(() => (last?.userId === user.id ? last : undefined))
  const [confirmed, setConfirmed] = useConfirmations(quote?.rules, lines.length === 0)
  useUnsavedWarning(lines.length > 0)

  const { province, ward } = contact
  // Whoever it belongs to may have other prices. A half number belongs to nobody.
  const phone = contact.phone.replace(/\D/g, '').length >= 8 ? contact.phone.trim() : ''
  const asked = useMemo(
    () =>
      lines.length > 0 && lines.every((l) => l.quantity.trim())
        ? { lines: lines.map((l) => ({ ...l, quantity: readQuantity(l.quantity) })), delivery, ...(delivery === 'Delivery' && ward && { ward, province }), ...(discount.trim() && { discount: readDiscount(discount) }), ...(code && { code }), ...(phone && { phone }) }
        : undefined,
    [lines, delivery, ward, province, discount, code, phone],
  )

  // A refused order asks again, because a price, the stock or the fee may have changed.
  useEffect(() => {
    let current = true
    setQuote(undefined)
    setQuoteError(undefined)
    if (!asked) return
    const timer = setTimeout(() => {
      api.post<Quote>('/online-orders/quote', asked).then(
        (q) => current && setQuote(q),
        (e: unknown) => current && setQuoteError(e),
      )
    }, 250)
    return () => {
      current = false
      clearTimeout(timer)
    }
  }, [asked, order.error])

  useEffect(() => {
    if (quote && !quote.paymentChoices.includes(payment) && quote.paymentChoices[0]) setPayment(quote.paymentChoices[0])
  }, [quote, payment])

  const [asksForPlace, setAsksForPlace] = useState(false)
  useEffect(() => {
    if (quote) setAsksForPlace(quote.asksForPlace)
  }, [quote])

  const choosePlace = useCallback((place: Place) => setContact((all) => ({ ...all, ...place })), [])
  const set = (field: keyof typeof noContact) => (e: { target: { value: string } }) => setContact((all) => ({ ...all, [field]: e.target.value }))
  const change = (line: Line, patch: Partial<Line>) => setLines((all) => all.map((l) => (l === line ? { ...l, ...patch } : l)))
  const isPlain = (l: Line, variantId: string) => l.variantId === variantId && !l.extras?.length && !l.note?.trim()
  const add = (variantId: string) => {
    // What is weighed has to be typed.
    const isTyped = isDivided(catalog.find(variantId)?.unit)
    setLines((all) =>
      all.some((l) => isPlain(l, variantId)) && !isTyped
        ? all.map((l) => (isPlain(l, variantId) ? { ...l, quantity: /^\d+$/.test(l.quantity) ? String(Number(l.quantity) + 1) : '1' } : l))
        : [...all, { variantId, quantity: isTyped ? '' : '1' }],
    )
  }

  const done = (saved: Order, { trackingToken }: OrderBody) => {
    last = { order: saved, token: trackingToken, userId: user.id }
    setTaken(last)
    setLines([])
    setContact(noContact)
    setSource('')
    setDiscount('')
    setReason('')
    setCode('')
    setConfirmed([])
  }

  const waitsFor = quote?.lines.map((line) => line.expectedOn).filter((day) => day !== null).sort().at(-1)
  const isReady = quote && !quote.needsPlace && quote.problems.length === 0 && !quote.codeProblem && isAllowed(quote.rules, confirmed) && quote.paymentChoices.includes(payment)
  const error = order.error
  return (
    <>
      <h1>{t('Write down an order')}</h1>
      <p className="muted">{t('For a customer who calls or writes a message. The goods are kept for them at once.')}</p>
      <ErrorBox error={catalog.error} />
      {order.unanswered && <UnansweredNotice what={t('order')} onRetry={() => void order.retry(done)} onDiscard={order.discard} />}
      <form
        onKeyDown={keepEnter}
        onSubmit={(e) => {
          e.preventDefault()
          if (!isReady || !asked) return
          const isSent = delivery === 'Delivery'
          void order.submit(
            {
              trackingToken: newToken(),
              lines: asked.lines,
              delivery,
              payment,
              source,
              contact: Object.fromEntries(Object.entries(contact).filter(([key, value]) => value.trim() && (key === 'address' ? isSent : key === 'ward' || key === 'province' ? isSent && quote.asksForPlace : true))),
              expectedTotal: quote.total,
              ...(discount.trim() && { discount: readDiscount(discount), ...(reason.trim() && { discountReason: reason.trim() }) }),
              ...(deposit.trim() && { deposit }),
              ...(waitsFor && { waitsFor }),
              ...(code && { code }),
              ...(confirmed.length > 0 && { confirmedRules: confirmed }),
            },
            done,
          )
        }}
      >
        <fieldset className="counter" disabled={order.busy || order.unanswered} style={{ border: 0, padding: 0, margin: 0 }}>
          <div className="shelf">
            <ProductTiles most={8} items={catalog.forSale} onChoose={(item) => add(item.id)} />
            <section className="card">
              <h2>{t('Customer')}</h2>
              <Field label={t('Where the order came from')} error={fieldError(error, 'source')}>
                <select value={source} onChange={(e) => setSource(e.target.value)} required>
                  <option value="">{t('Choose…')}</option>
                  {Object.entries(sourceNames).filter(([key]) => key !== 'Web').map(([key, name]) => (
                    <option key={key} value={key}>
                      {name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t('Name')} error={fieldError(error, 'contact.name')}>
                <input value={contact.name} onChange={set('name')} required maxLength={100} autoComplete="off" />
              </Field>
              <Field label={t('Phone number')} error={fieldError(error, 'contact.phone')}>
                <input value={contact.phone} onChange={set('phone')} type="tel" required maxLength={20} autoComplete="off" />
              </Field>
              <Field label={t('Email (optional)')} error={fieldError(error, 'contact.email')}>
                <input value={contact.email} onChange={set('email')} type="email" maxLength={254} autoComplete="off" />
              </Field>
              <Field label={t('How the customer gets it')}>
                <select value={delivery} onChange={(e) => setDelivery(e.target.value as typeof delivery)}>
                  <option value="Delivery">{t('Delivery')}</option>
                  <option value="Pickup">{t('Pick up')}</option>
                </select>
              </Field>
              {delivery === 'Delivery' && (
                <>
                  {asksForPlace && <PlaceFields place={{ province, ward }} onChange={choosePlace} error={fieldError(error, 'contact.ward')} />}
                  <Field label={asksForPlace ? t('Number and street') : t('Address')} error={fieldError(error, 'contact.address')}>
                    <textarea value={contact.address} onChange={set('address')} required rows={2} maxLength={300} />
                  </Field>
                </>
              )}
              <Field label={t('Note (optional)')} error={fieldError(error, 'contact.note')}>
                <textarea value={contact.note} onChange={set('note')} rows={2} maxLength={500} />
              </Field>
            </section>
          </div>
          <aside className="slip" aria-label={t('Order')}>
            {taken && <TakenNotice key={taken.order.id} {...taken} onClose={() => ((last = undefined), setTaken(undefined))} />}
            {lines.length === 0 && !taken && <p className="muted">{t('Tap a product to begin.')}</p>}
            {lines.length > 0 && (
              <ul className="cart-lines" aria-label={t('Products of the order')}>
                {lines.map((line, index) => {
                  const item = catalog.find(line.variantId)
                  const priced = quote?.lines[index]
                  return (
                    <li key={index}>
                      <span className="letters" aria-hidden="true">{item?.product.name.slice(0, 2)}</span>
                      <div className="cart-name">
                        <strong>{item?.name}</strong>
                        {priced && <small className="muted">{formatMoney(priced.unitPrice)}</small>}
                      </div>
                      <span className="cart-amount">{priced ? formatMoney(priced.lineTotal) : '…'}</span>
                      <button type="button" className="plain cart-remove" aria-label={t('Remove {name}', { name: item?.name })} onClick={() => setLines((all) => all.filter((l) => l !== line))}>
                        <Sign name="close" />
                      </button>
                      <div className="cart-tools">
                        <span className="stepper">
                          <button type="button" className="plain" aria-label={t('One less of {name}', { name: item?.name })} disabled={!isWhole(line) || Number(line.quantity) <= 1} onClick={() => change(line, { quantity: String(Number(line.quantity) - 1) })}>
                            <Sign name="minus" />
                          </button>
                          <input aria-label={t('Quantity of {name}', { name: item?.name })} value={line.quantity} inputMode="decimal" onChange={(e) => change(line, { quantity: e.target.value })} />
                          <button type="button" className="plain" aria-label={t('One more of {name}', { name: item?.name })} disabled={!isWhole(line)} onClick={() => change(line, { quantity: String(Number(line.quantity) + 1) })}>
                            <Sign name="plus" />
                          </button>
                        </span>
                      </div>
                      {item && takesNote(item) && (
                        <div className="cart-extras">
                          <ExtrasFields groups={item.extras} chosen={line.extras} onChange={(extras) => change(line, { extras })} note={{ value: line.note ?? '', onChange: (note) => change(line, { note }) }} name={item.name} />
                        </div>
                      )}
                    </li>
                  )
                })}
              </ul>
            )}
            {lines.length > 0 && (
              <div className="cart-all">
                <Field label={t('Discount on everything')} error={fieldError(error, 'discount')}>
                  <input value={discount} placeholder={t('10% or 5000')} onChange={(e) => setDiscount(e.target.value)} />
                </Field>
                {discount.trim() && (
                  <Field label={t('Reason for the discount')} error={fieldError(error, 'discountReason')}>
                    <input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
                  </Field>
                )}
                <CodeField code={code} onChange={setCode} problem={quote?.codeProblem} name={quote?.rules.find((r) => r.code)?.name} />
                <Field label={t('How the customer pays')} error={fieldError(error, 'payment')}>
                  <select value={payment} onChange={(e) => setPayment(e.target.value as PaymentChoice)}>
                    {(quote?.paymentChoices ?? [payment]).map((choice) => (
                      <option key={choice} value={choice}>
                        {payNames[choice]}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label={t('Deposit in advance (optional, the rest is due with the goods)')} error={fieldError(error, 'deposit')}>
                  <MoneyInput value={deposit} onChange={setDeposit} />
                </Field>
              </div>
            )}
            {[...new Map(quote?.lines.filter((line) => line.expectedOn).map((line) => [line.variantId, line])).values()].map((line) => (
              <p className="notice" key={line.variantId}>
                {t('{name} is not there yet. It should come on {day}.', { name: catalog.find(line.variantId)?.name, day: formatDate(line.expectedOn!) })}
              </p>
            ))}
            {quote?.problems.map((problem) => (
              <p className="notice" key={problem}>
                {problem}
              </p>
            ))}
            {quote && <SaleRules rules={quote.rules} currency={quote.currency} confirmed={confirmed} onConfirm={setConfirmed} />}
            {quote && (
              <dl className="facts">
                <dt>{t('Products')}</dt>
                <dd>{formatMoney(quote.goodsTotal, quote.currency)}</dd>
                {delivery === 'Delivery' && (
                  <>
                    <dt>{t('Delivery')}</dt>
                    <dd>{quote.needsPlace ? t('Choose the ward first') : formatMoney(quote.deliveryFee, quote.currency)}</dd>
                  </>
                )}
                <dt>{t('Expected')}</dt>
                <dd>
                  {describeDays(quote.arrives)} {quote.carrier && t('with {carrier}', { carrier: quote.carrier })}
                </dd>
              </dl>
            )}
            {lines.length > 0 && (
              <button className="wide" disabled={!isReady}>
                {quote && !quote.needsPlace ? t('Save the order for {total}', { total: formatMoney(quote.total, quote.currency) }) : t('Save the order')}
              </button>
            )}
            <ErrorBox error={quoteError ?? error} />
          </aside>
        </fieldset>
      </form>
    </>
  )
}
