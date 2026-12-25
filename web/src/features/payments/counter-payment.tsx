import { useCallback, useEffect, useMemo, useState } from 'react'
import { renderSVG } from 'uqr'
import { CashAmounts } from './cash-amounts'
import { GiftCardsField } from './gift-cards'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { isAmount, isLess, subtract } from '../../shared/lib/amount'
import { currencyDecimals, formatMoney, takesGiftCards } from '../../shared/lib/format'
import { vietQr } from '../../shared/lib/viet-qr'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { t } from '../../shared/i18n/t'

/** Where customers send their money. */
export interface TransferAccount {
  bankName: string
  bankCode: string | null
  accountNumber: string
  holder: string
}

/** What a request about money at the counter says about it. */
export interface PaymentPart {
  transfer?: { amount: string; reference: string }
  cashReceived?: string
  giftCards?: { code: string; amount: string }[]
}

/** The code of a card is worth its money, so a request with one waits in this tab only, and signing out forgets it. */
export const hasCardCode = (body: PaymentPart) => Boolean(body.giftCards?.length)

/** A card that the customer gave. The code stays in the memory of this page. */
interface UsedCard {
  code: string
  id: string
  lastFour: string
  balance: string
}

type Way = 'cash' | 'transfer' | 'both'

export interface PaymentDraft {
  way: Way
  part: string
  cashReceived: string
  reference: string
}

/** Short, and without letters and digits that look alike, because some people type it. */
function newReference() {
  const signs = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'
  return `POS${Array.from(crypto.getRandomValues(new Uint8Array(7)), (n) => signs[n % signs.length]).join('')}`
}

/**
 * How a customer at the counter pays: in cash, by bank transfer, or a part of each. Gift cards pay first.
 * @param total What they have to pay. Undefined while nobody knows it.
 * @param takesCards Not for a debt, for another gift card, and at a till without a connection.
 */
export function useCounterPayment(total: string | undefined, takesCards = false) {
  const [given, setGiven] = useState<UsedCard[]>([])
  const clearCards = useCallback(() => setGiven((all) => (all.length > 0 ? [] : all)), [])
  const user = useUser()
  const mayTransfer = can(user, 'TakeTransfers', 'ConfirmPayments')
  const [chosen, setChosen] = useState<Way>('cash')
  const [part, setPart] = useState('')
  const [cashReceived, setCashReceived] = useState('')
  const [reference, setReference] = useState(newReference)
  const decimals = currencyDecimals()
  // Every card pays as much as it can, in the order in which the customer gave them.
  let due = total
  const cards = given.map((card) => {
    const amount = due === undefined ? '0' : isLess(card.balance, due, decimals) ? card.balance : due
    if (due !== undefined) due = subtract(due, amount, decimals)
    return { ...card, amount }
  })
  const way = mayTransfer && due !== undefined && Number(due) > 0 ? chosen : 'cash'

  const typed = part.trim()
  const partProblem =
    way !== 'both' || !typed ? undefined
    : !isAmount(typed, decimals) ? t('Enter an amount, without spaces, commas or unneeded dots.')
    : Number(typed) === 0 || !isLess(typed, due!, decimals) ? t('This has to be a part of the total.')
    : undefined
  const transferred = way === 'transfer' ? due : way === 'both' && typed && !partProblem ? typed : undefined
  const cash = due === undefined || (way === 'both' && !transferred) ? undefined : transferred ? subtract(due, transferred, decimals) : due
  const received = way === 'transfer' ? '' : cashReceived.trim()
  const cashProblem =
    !received || cash === undefined ? undefined
    : !isAmount(received, decimals) ? t('Enter an amount, without spaces, commas or unneeded dots.')
    : isLess(received, cash, decimals) ? t('This is less than the total.')
    : undefined

  return {
    cards, takesCards: takesCards && takesGiftCards(),
    addCard: (card: UsedCard) => setGiven((all) => (all.some((c) => c.id === card.id) ? all : [...all, card])),
    clearCards,
    removeCard: (id: string) => setGiven((all) => all.filter((c) => c.id !== id)),
    /** What the cards leave to pay. */
    rest: due,
    way, mayTransfer, choose: setChosen, part, setPart, partProblem, cashReceived, setCashReceived, cashProblem, reference, transferred,
    /** What has to be there in cash. */
    cash,
    received,
    isReady: cash !== undefined && !cashProblem,
    /** What the server gets. */
    body: { ...(transferred && { transfer: { amount: transferred, reference } }), ...(received && { cashReceived: received }), ...(cards.some((c) => Number(c.amount) > 0) && { giftCards: cards.filter((c) => Number(c.amount) > 0).map((c) => ({ code: c.code, amount: c.amount })) }) } satisfies PaymentPart,
    /** What the customer has chosen so far. It belongs to the sale, so it waits together with it. */
    draft: { way: chosen, part, cashReceived, reference } satisfies PaymentDraft,
    /** Without a draft, the next customer begins. */
    reset: (draft?: PaymentDraft) => {
      setGiven([])
      setChosen(draft?.way ?? 'cash')
      setPart(draft?.part ?? '')
      setCashReceived(draft?.cashReceived ?? '')
      setReference(draft?.reference ?? newReference())
    },
  }
}

export type CounterPaymentState = ReturnType<typeof useCounterPayment>

/** What the button says that takes the money. */
export const takeText = ({ way, rest, cards }: CounterPaymentState, cash: string, transfer: string, both: string) =>
  cards.length > 0 && rest !== undefined && Number(rest) === 0 ? t('Pay with the gift card') : { cash, transfer, both }[way]

function TransferCode({ account, amount, reference, currency }: { account: TransferAccount; amount: string; reference: string; currency: string }) {
  const code = useMemo(() => {
    const text = vietQr(account.bankCode, account.accountNumber, amount, currency, reference)
    return text && renderSVG(text, { border: 2 })
  }, [account, amount, currency, reference])
  return (
    <div className="transfer-code">
      {code && <img src={`data:image/svg+xml,${encodeURIComponent(code)}`} alt={t('Code for the banking app of the customer')} width="180" height="180" />}
      <dl>
        <dt>{t('Bank')}</dt>
        <dd>{account.bankName}</dd>
        <dt>{t('Account')}</dt>
        <dd>
          {account.accountNumber}, {account.holder}
        </dd>
        <dt>{t('Amount')}</dt>
        <dd>{formatMoney(amount, currency)}</dd>
        <dt>{t('Message')}</dt>
        <dd>{reference}</dd>
      </dl>
    </div>
  )
}

interface Props {
  payment: CounterPaymentState
  currency: string
  /** The last refusal of the server. */
  error?: unknown
  /** The one that a till remembers. Without it, the server is asked. */
  account?: TransferAccount | null | 'unknown'
}

/** Asks how the customer pays, and shows the code for their banking app. */
export function CounterPayment({ payment, currency, error, account: remembered }: Props) {
  const { way, mayTransfer, transferred, cash } = payment
  const [loaded, setLoaded] = useState<TransferAccount | null>()
  const [loadError, setLoadError] = useState<unknown>()
  const isNeeded = way !== 'cash' && remembered === undefined && loaded === undefined
  useEffect(() => {
    if (isNeeded) api.get<{ account: TransferAccount | null }>('/counter-sales/transfer-account').then((r) => setLoaded(r.account), setLoadError)
  }, [isNeeded])
  const account = remembered === undefined ? loaded : remembered
  const ways: [Way, string][] = [['cash', t('Cash')], ['transfer', t('Bank transfer')], ['both', t('Some of both')]]
  return (
    <div className="counter-payment">
      {payment.takesCards && <GiftCardsField payment={payment} currency={currency} />}
      {fieldError(error, 'giftCards') && <p className="error">{fieldError(error, 'giftCards')}</p>}
      {payment.cards.length > 0 && payment.rest !== undefined && Number(payment.rest) > 0 && <p>{t('Left to pay: {rest}', { rest: formatMoney(payment.rest, currency) })}</p>}
      {mayTransfer && (payment.rest === undefined || Number(payment.rest) > 0) && (
        <div className="tabs" role="group" aria-label={t('How the customer pays')}>
          {ways.map(([key, name]) => (
            <button key={key} type="button" className="secondary" aria-pressed={way === key} onClick={() => payment.choose(key)}>
              {name}
            </button>
          ))}
        </div>
      )}
      {way === 'both' && (
        <Field label={t('By bank transfer')} error={payment.partProblem}>
          <MoneyInput value={payment.part} onChange={payment.setPart} required />
        </Field>
      )}
      {way !== 'cash' && (
        <>
          {account && account !== 'unknown' && transferred && <TransferCode account={account} amount={transferred} reference={payment.reference} currency={currency} />}
          {account === null && <p className="warning">{t('The shop has no bank account in AnyShop yet, so there is no code to scan. The owner enters it on the page “Security”.')}</p>}
          {account === 'unknown' && <p className="warning">{t('This till does not know the bank account yet. It learns it the next time there is a connection.')}</p>}
          <ErrorBox error={loadError} />
          {fieldError(error, 'transfer') && <p className="error">{fieldError(error, 'transfer')}</p>}
          <p className="muted">{t('Look at the bank account of the shop, not only at the phone of the customer. Complete the sale when the money is there.')}</p>
        </>
      )}
      {way !== 'transfer' && cash !== undefined && Number(cash) > 0 && (
        <>
          {way === 'both' && <p className="cash-rest">{t('In cash: {cash}', { cash: formatMoney(cash, currency) })}</p>}
          <Field label={t('Cash received (optional, shows the change)')} error={payment.cashProblem ?? fieldError(error, 'cashReceived')}>
            <MoneyInput value={payment.cashReceived} onChange={payment.setCashReceived} />
          </Field>
          <CashAmounts total={cash} value={payment.cashReceived} onChoose={payment.setCashReceived} />
        </>
      )}
    </div>
  )
}
