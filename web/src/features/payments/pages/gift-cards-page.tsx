import { useCallback, useEffect, useState } from 'react'
import { CounterPayment, takeText, useCounterPayment } from '../counter-payment'
import type { GiftCard } from '../gift-cards'
import { newGiftCode } from '../gift-codes'
import { ShiftSelect, useShift } from '../shift-select'
import { can, useUser } from '../../account/user-context'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import type { Actor, Decimal } from '../../../shared/api/types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { isAmount } from '../../../shared/lib/amount'
import { subtractAmount } from '../../../shared/lib/amounts'
import { currencyDecimals, formatMoney, formatTime, shopCurrency, shopName, sellsGiftCards } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { Barcode } from '../../../shared/ui/barcode'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface SellBody {
  locationId: string
  code: string
  amount: string
  transfer?: string
  reference?: string
  cashShiftId?: string
}

interface Sold {
  code: string
  amount?: string
}

/** The only moment in which anybody sees the code. The shop keeps nothing that shows it again. */
function NewCard({ card, onClose }: { card: Sold; onClose: () => void }) {
  return (
    <section className="new-gift-card" aria-label={t('The new gift card')}>
      <div className="gift-card">
        <small>{shopName()}</small>
        <strong>{t('Gift card')}</strong>
        {card.amount && <span className="gift-card-amount">{formatMoney(card.amount, shopCurrency())}</span>}
        <Barcode text={card.code} />
        <span className="gift-card-code">{card.code}</span>
      </div>
      <p className="warning no-print">{t('Print it or write the code down now. Nobody can see it again, also not the owner. Whoever has the code can spend the money.')}</p>
      <p className="no-print">
        <button type="button" onClick={() => window.print()}>
          {t('Print the card')}
        </button>{' '}
        <button type="button" className="secondary" onClick={onClose}>
          {t('The customer has it')}
        </button>
      </p>
    </section>
  )
}

function SellCard({ locationId, onSold }: { locationId: string; onSold: (card: Sold) => void }) {
  const [amount, setAmount] = useState('')
  const request = useSafeSubmit<SellBody, void>('gift card', '/gift-cards', { isPersonal: true })
  const shift = useShift(locationId, request.error)
  const isFine = isAmount(amount.trim(), currencyDecimals()) && Number(amount) > 0
  const payment = useCounterPayment(isFine ? amount.trim() : undefined)
  const done = (_: void, body: SellBody) => {
    setAmount('')
    payment.reset()
    onSold({ code: body.code, amount: body.amount })
  }
  return (
    <>
      {request.unanswered && <UnansweredNotice what={t('gift card')} onRetry={() => void request.retry(done)} onDiscard={request.discard} />}
      <form
        className="card wide"
        aria-label={t('Sell a gift card')}
        onSubmit={(e) => {
          e.preventDefault()
          if (!isFine || !payment.isReady) return
          const { transfer } = payment.body
          void request.submit({ locationId, code: newGiftCode(), amount: amount.trim(), ...(transfer && { transfer: transfer.amount, reference: transfer.reference }), ...(shift.id && { cashShiftId: shift.id }) }, done)
        }}
      >
        <h2>{t('Sell a gift card')}</h2>
        <ShiftSelect shift={shift} />
        <Field label={t('How much is on it')} error={fieldError(request.error, 'amount')}>
          <MoneyInput value={amount} onChange={setAmount} required />
        </Field>
        {isFine && <CounterPayment payment={payment} currency={shopCurrency()} error={request.error} />}
        <button disabled={request.busy || request.unanswered || !isFine || !payment.isReady}>{takeText(payment, t('Take cash and make the card'), t('The money has arrived, make the card'), t('Take both and make the card'))}</button>
        <ErrorBox error={request.error} />
      </form>
    </>
  )
}

interface Move {
  id: string
  kind: 'Sold' | 'Spent' | 'GivenBack' | 'PaidOut'
  amount: Decimal
  cash: Decimal
  reference: string | null
  orderId: string | null
  createdAt: string
  actor: Actor
}

const kinds: Record<Move['kind'], string> = { Sold: t('Sold'), Spent: t('Paid for an order'), GivenBack: t('Goods came back'), PaidOut: t('Paid back in cash') }

function CardDetails({ card, locationId, onChanged, onNewCode }: { card: GiftCard; locationId: string; onChanged: () => void; onNewCode: (card: Sold) => void }) {
  const history = useLoad<{ card: GiftCard; moves: Move[] }>(`/gift-cards/${card.id}`)
  const user = useUser()
  const [reason, setReason] = useState('')
  const [payoutId] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  const shift = useShift(locationId, error)
  const replace = () =>
    void run(async () => {
      const code = newGiftCode()
      await api.post(`/gift-cards/${card.id}/replace`, { code, reason })
      onNewCode({ code })
      onChanged()
    })
  const payOut = () =>
    void run(async () => {
      await api.post(`/gift-cards/${card.id}/pay-out`, { payoutId, locationId, expectedAmount: card.balance, reason, ...(shift.id && { cashShiftId: shift.id }) })
      await history.reload()
      onChanged()
    })
  return (
    <div className="card wide">
      <ErrorBox error={history.error} />
      <ul className="moves" aria-label={t('What happened to the card …{lastFour}', { lastFour: card.lastFour })}>
        {history.data?.moves.map((m) => (
          <li key={m.id}>
            <span>
              {m.orderId ? <a href={`#/orders/${m.orderId}`}>{kinds[m.kind]}</a> : kinds[m.kind]}
              <small className="muted">
                {formatTime(m.createdAt)}, <ActorName actor={m.actor} />
                {m.kind === 'Sold' && m.cash !== m.amount && `, ${t('{amount} by bank transfer', { amount: formatMoney(subtractAmount(m.amount, m.cash)) })}${m.reference ? ` (${m.reference})` : ''}`}
              </small>
            </span>
            <strong>{formatMoney(m.amount)}</strong>
          </li>
        ))}
      </ul>
      {can(user, 'ConfirmPayments') && user.type === 'Human' && Number(card.balance) > 0 && (
        <>
          <Field label={t('Reason, if you change something')} error={fieldError(error, 'reason')}>
            <input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
          </Field>
          <p className="tools">
            <button type="button" className="secondary" disabled={busy || !reason.trim()} onClick={replace}>
              {t('Lost: give it a new code')}
            </button>
            {locationId && (
              <button type="button" className="secondary" disabled={busy || !reason.trim()} onClick={payOut}>
                {t('Pay {balance} back in cash', { balance: formatMoney(card.balance) })}
              </button>
            )}
          </p>
          <ErrorBox error={error} />
        </>
      )}
    </div>
  )
}

function AllCards({ locationId, turn, onNewCode }: { locationId: string; turn: number; onNewCode: (card: Sold) => void }) {
  const [lastFour, setLastFour] = useState('')
  const [withMoney, setWithMoney] = useState(true)
  const [cards, setCards] = useState<{ owed: Decimal; cards: GiftCard[]; hasMore: boolean }>()
  const [openId, setOpenId] = useState('')
  const { error, run } = useAction()
  const query = `withMoney=${withMoney}${lastFour.trim().length === 4 ? `&lastFour=${encodeURIComponent(lastFour.trim())}` : ''}`
  const load = useCallback((before?: string) => run(async () => {
    const page = await api.get<NonNullable<typeof cards>>(`/gift-cards?${query}${before ? `&before=${before}` : ''}`)
    setCards((now) => (before && now ? { ...page, cards: [...now.cards, ...page.cards] } : page))
  }), [query, run])
  useEffect(() => void load(), [load, turn])
  return (
    <section className="no-print">
      <h2>{t('All gift cards')}</h2>
      <ErrorBox error={error} />
      {cards && <p>{t('The shop owes {owed} on gift cards.', { owed: formatMoney(cards.owed) })}</p>}
      <div className="row">
        <Field label={t('The last four signs')}>
          <input value={lastFour} maxLength={4} onChange={(e) => setLastFour(e.target.value)} />
        </Field>
        <label className="check">
          <input type="checkbox" checked={withMoney} onChange={(e) => setWithMoney(e.target.checked)} /> {t('Only cards with money')}
        </label>
      </div>
      {cards?.cards.length === 0 && <p className="muted">{t('No card fits.')}</p>}
      <ul className="gift-card-list">
        {cards?.cards.map((card) => (
          <li key={card.id}>
            <button type="button" className="plain" aria-expanded={openId === card.id} onClick={() => setOpenId(openId === card.id ? '' : card.id)}>
              <span>
                …{card.lastFour} <small className="muted">{formatTime(card.createdAt)}</small>
              </span>
              <strong>{formatMoney(card.balance)}</strong>
            </button>
            {openId === card.id && <CardDetails key={card.balance} card={card} locationId={locationId} onChanged={() => void load()} onNewCode={onNewCode} />}
          </li>
        ))}
      </ul>
      {cards?.hasMore && (
        <button type="button" className="secondary" onClick={() => void load(cards.cards.at(-1)!.id)}>
          {t('Show older cards')}
        </button>
      )}
    </section>
  )
}

/** Sells gift cards, and shows those that exist (rule 6.10). */
export function GiftCardsPage() {
  const user = useUser()
  const locations = useLoad<Location[]>('/locations')
  const [locationId, setLocationId] = useState('')
  const [sold, setSold] = useState<Sold>()
  const [turn, setTurn] = useState(0)
  const show = (card: Sold) => {
    setSold(card)
    setTurn((n) => n + 1)
    window.scrollTo(0, 0)
  }
  return (
    <>
      <div className="no-print">
        <h1>{t('Gift cards')}</h1>
        <p className="muted">{t('A gift card is money that the shop owes until somebody spends it. That is why selling one is no sale in the reports. Customers pay with it on the page “Sell”.')}</p>
        <ErrorBox error={locations.error} />
        <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} />
      </div>
      {sold ? <NewCard card={sold} onClose={() => setSold(undefined)} /> : locationId && sellsGiftCards() && can(user, 'Sell') && <div className="no-print"><SellCard key={locationId} locationId={locationId} onSold={show} /></div>}
      {can(user, 'ConfirmPayments', 'KeepBooks') && <AllCards locationId={locationId} turn={turn} onNewCode={show} />}
    </>
  )
}
