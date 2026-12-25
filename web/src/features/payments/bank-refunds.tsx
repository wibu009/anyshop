import { useState } from 'react'
import { useSensitiveAction } from '../account/use-sensitive-action'
import { can, useUser } from '../account/user-context'
import { ShiftSelect, useShift } from './shift-select'
import type { RefundRequest } from '../online/types'
import type { Order } from '../orders/types'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useSafeSubmit } from '../../shared/hooks/use-safe-submit'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { UnansweredNotice } from '../../shared/ui/unanswered-notice'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

interface Props {
  order: Order
  onChanged: (order: Order) => void
}

function RefundForm({ order, onChanged }: Props) {
  const [amount, setAmount] = useState(order.owed)
  const [destination, setDestination] = useState('')
  const request = useSafeSubmit<{ orderId: string; amount: string; destination: string }, Order>(`refund of order ${order.id}`, '/refund-requests')
  const { busy, error, unanswered } = request
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void request.submit({ orderId: order.id, amount, destination }, onChanged)
      }}
    >
      <h3>{t('The shop owes the customer {owed}', { owed: formatMoney(order.owed, order.currency) })}</h3>
      {unanswered && <UnansweredNotice what={t('refund')} onRetry={() => void request.retry(onChanged)} onDiscard={request.discard} />}
      <Field label={t('Amount to pay back')} error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label={t('Bank account of the customer')} error={fieldError(error, 'destination')}>
        <input value={destination} onChange={(e) => setDestination(e.target.value)} required maxLength={300} />
      </Field>
      <button disabled={busy || unanswered}>{t('Ask for the refund')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/**
 * The customer is at the counter and gets back what the shop owes for an online order, such as the deposit of a cancelled one.
 * What a gift card paid goes back to the card. The return of goods from a counter sale does the same by itself.
 */
function CounterRefund({ order, onChanged }: Props) {
  const [isCash, setIsCash] = useState(true)
  const [amount, setAmount] = useState(order.owed)
  const { busy, error, run } = useAction()
  const shift = useShift(order.locationId, error)
  const pay = () =>
    void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/pay-back`, {
      expectedOwed: order.owed, ...(isCash ? { amount, ...(shift.id && { cashShiftId: shift.id }) } : { onlyGiftCards: true }),
    })))
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        pay()
      }}
    >
      <h3>{t('Pay {owed} back at the counter', { owed: formatMoney(order.owed, order.currency) })}</h3>
      {order.payments.some((p) => p.method === 'GiftCard') && (
        <>
          <p className="muted">{t('What a gift card paid goes back to the card first. Only the rest is cash.')}</p>
          <label className="check">
            <input type="checkbox" checked={!isCash} onChange={(e) => setIsCash(!e.target.checked)} />{' '}{t('Only to the gift card. The customer is not here')}
          </label>
        </>
      )}
      {isCash && (
        <>
          <Field label={t('Amount to pay back')} error={fieldError(error, 'amount')}>
            <MoneyInput value={amount} onChange={setAmount} required />
          </Field>
          <ShiftSelect shift={shift} />
        </>
      )}
      <button disabled={busy}>{isCash ? t('Pay back now') : t('Put it back on the card')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function RefundCard({ order, request, onChanged }: Props & { request: RefundRequest }) {
  const user = useUser()
  const { busy, error, run, dialog } = useSensitiveAction()
  const decide = (decision: string) => void run(async () => onChanged(await api.post<Order>(`/refund-requests/${request.id}/${decision}`)))
  return (
    <section className="card">
      <h3>{t('Refund of {amount}', { amount: formatMoney(request.amount, order.currency) })}</h3>
      <p>
        {request.destination === null ? t('Your role does not show the bank account.') + ' ' : request.destination && <>{t('To: {destination}.', { destination: request.destination })}{' '}</>}
        <span className="muted">
          {t('Asked for by')}{' '}<ActorName actor={request.requestedBy} />, {formatTime(request.requestedAt)}.
          {request.decidedBy && (
            <>
              {' '}{t('{status} by', { status: say(request.status) })}{' '}<ActorName actor={request.decidedBy} />.
            </>
          )}
        </span>
      </p>
      {request.status === 'Waiting' && can(user, 'ApproveRefunds') && (
        <>
          <p className="muted">{t('Send the money first, then approve. Someone else than the person who asked has to do it.')}</p>
          <button type="button" disabled={busy} onClick={() => decide('approve')}>
            {t('Money is sent, approve')}
          </button>{' '}
          <button type="button" className="secondary" disabled={busy} onClick={() => decide('reject')}>
            {t('Reject')}
          </button>
        </>
      )}
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}

/** What the shop still owes for an order, and the refunds to a bank account that somebody asked for. */
export function BankRefunds({ order, onChanged, canAsk = true }: Props & { canAsk?: boolean }) {
  const user = useUser()
  const mayAsk = can(user, 'ConfirmPayments') || (!order.online && can(user, 'TakeReturns'))
  return (
    <>
      {order.owed !== '0' && canAsk && !mayAsk && !can(user, 'TakeReturns') && order.refundRequests.every((r) => r.status !== 'Waiting') && (
        <p className="warning">{t('The shop owes the customer {owed}. Somebody who may ask for refunds has to go on here.', { owed: formatMoney(order.owed, order.currency) })}</p>
      )}
      {order.owed !== '0' && canAsk && mayAsk && <RefundForm key={`${order.owed} ${order.refundRequests.length}`} order={order} onChanged={onChanged} />}
      {order.online && order.owed !== '0' && canAsk && can(user, 'TakeReturns') && order.refundRequests.every((r) => r.status !== 'Waiting') && <CounterRefund key={order.owed} order={order} onChanged={onChanged} />}
      {order.refundRequests.map((request) => (
        <RefundCard key={request.id} order={order} request={request} onChanged={onChanged} />
      ))}
    </>
  )
}

export function RemoveDetails({ order, onChanged }: Props) {
  const removal = useSensitiveAction()
  return (
    <details>
      <summary>{t('Remove the personal details')}</summary>
      <p className="muted">{t('If the customer asks for it. The order and its amounts stay.')}</p>
      <button
        type="button"
        className="secondary"
        disabled={removal.busy}
        onClick={() =>
          confirm(t('Remove name, phone, address and bank account of this customer? This cannot be undone.')) &&
          void removal.run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/remove-contact`)))
        }
      >
        {t('Remove them')}
      </button>
      <ErrorBox error={removal.error} />
      {removal.dialog}
    </details>
  )
}
