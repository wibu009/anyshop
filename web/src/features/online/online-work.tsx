import { useState } from 'react'
import type { GatewayPayment, OnlineOrder, RefundRequest, Shipment } from './types'
import { useSensitiveAction } from '../account/use-sensitive-action'
import { can, useUser } from '../account/user-context'
import type { Order } from '../orders/types'
import { ShiftSelect, useShift } from '../payments/shift-select'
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
  online: OnlineOrder
  onChanged: (order: Order) => void
}

const shipmentStates = { OnTheWay: t('On the way'), Delivered: t('Delivered'), Failed: t('Delivery failed, on the way back'), CameBack: t('Back in the shop') }

const requestNames = { transfer: t('transfer'), shipment: t('shipment'), return: t('return'), 'online refund': t('online refund'), refund: t('refund') }

/** Keeps a request with money or goods until the server gives a clear answer, also over a reload. */
function useOrderRequest<TBody extends object>(name: keyof typeof requestNames, path: string, { order, onChanged }: Props) {
  const request = useSafeSubmit<TBody, Order>(`${name} of order ${order.id}`, path)
  return {
    ...request,
    send: (body: TBody) => void request.submit(body, onChanged),
    notice: request.unanswered && <UnansweredNotice what={requestNames[name]} onRetry={() => void request.retry(onChanged)} onDiscard={request.discard} />,
  }
}

function TransferForm(props: Props) {
  const { order, online } = props
  const [amount, setAmount] = useState(online.due === '0' ? '' : online.due)
  const [reference, setReference] = useState('')
  const { busy, error, unanswered, notice, send } = useOrderRequest('transfer', '/bank-transfers', props)
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        send({ orderId: order.id, amount, ...(reference.trim() && { reference }) })
      }}
    >
      <h3>{t('Money arrived on the bank account')}</h3>
      {notice}
      <p className="muted">{t('Only what you see on the account, even if it is too much or too little.')}</p>
      <Field label={t('Amount')} error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label={t('Reference of the bank (optional)')} error={fieldError(error, 'reference')}>
        <input value={reference} onChange={(e) => setReference(e.target.value)} maxLength={200} />
      </Field>
      <button disabled={busy || unanswered}>{t('Record the transfer')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function SendForm(props: Props) {
  const { order, online } = props
  const [carrier, setCarrier] = useState(localStorage.getItem('anyshop.carrier') ?? '')
  const [trackingCode, setTrackingCode] = useState('')
  const { busy, error, unanswered, notice, send } = useOrderRequest('shipment', '/shipments', props)
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        localStorage.setItem('anyshop.carrier', carrier)
        send({ orderId: order.id, carrier, ...(trackingCode.trim() && { trackingCode }) })
      }}
    >
      <h3>{t('Send it')}</h3>
      {notice}
      {online.due !== '0' && <p>{t('The carrier has to collect {due}.', { due: formatMoney(online.due, order.currency) })}</p>}
      <Field label={t('Carrier')} error={fieldError(error, 'carrier')}>
        <input value={carrier} onChange={(e) => setCarrier(e.target.value)} required maxLength={100} />
      </Field>
      <Field label={t('Tracking code (optional)')} error={fieldError(error, 'trackingCode')}>
        <input value={trackingCode} onChange={(e) => setTrackingCode(e.target.value)} maxLength={100} />
      </Field>
      <button disabled={busy || unanswered}>{t('The carrier has the goods')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function HandOverForm({ order, online, onChanged }: Props) {
  const { busy, error, run } = useAction()
  const shift = useShift(order.locationId, error)
  const [cashReceived, setCashReceived] = useState('')
  const pays = online.due !== '0'
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          onChanged(
            await api.post<Order>(`/online-orders/${order.id}/hand-over`, {
              expectedAmount: online.due,
              ...(pays && shift.id && { cashShiftId: shift.id }),
              ...(pays && cashReceived && { cashReceived }),
            }),
          )
        })
      }}
    >
      <h3>{t('The customer is here')}</h3>
      {pays && (
        <>
          <p className="total">{t('{due} to pay', { due: formatMoney(online.due, order.currency) })}</p>
          <ShiftSelect shift={shift} />
          <Field label={t('Cash received (optional, shows the change)')} error={fieldError(error, 'cashReceived')}>
            <MoneyInput value={cashReceived} onChange={setCashReceived} />
          </Field>
        </>
      )}
      <button disabled={busy}>{pays ? t('Take cash and hand over') : t('Hand over')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function ShipmentCard(props: Props & { shipment: Shipment }) {
  const { order, shipment, onChanged } = props
  const user = useUser()
  const [reason, setReason] = useState('')
  const [collected, setCollected] = useState(shipment.toCollect)
  const [conditions, setConditions] = useState<Record<string, string>>({})
  const back = useOrderRequest('return', `/shipments/${shipment.id}/came-back`, props)
  const { busy, error, run } = useAction()
  const report = (body: object) => void run(async () => onChanged(await api.post<Order>(`/shipments/${shipment.id}/report`, body)))
  const isOpen = shipment.closedAt === null && can(user, 'ManageOnlineOrders')
  return (
    <section className="card">
      <h3>
        {shipment.carrier} {shipment.trackingCode}
      </h3>
      <p>
        <span className="state" data-tone={shipment.status === 'Failed' ? 'bad' : shipment.status === 'Delivered' ? 'good' : undefined}>
          {shipmentStates[shipment.status]}
        </span>{' '}
        <span className="muted">
          {t('Sent {sentAt} by', { sentAt: formatTime(shipment.sentAt) })}{' '}<ActorName actor={shipment.actor} />
        </span>
      </p>
      {shipment.failureReason && <p>{t('Why it failed: {failureReason}', { failureReason: shipment.failureReason })}</p>}
      {isOpen && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            report({ report: 'Delivered', ...(shipment.toCollect !== '0' && { collected }) })
          }}
        >
          {shipment.toCollect !== '0' && (
            <Field label={t('What the customer paid to the carrier')} error={fieldError(error, 'collected')}>
              <MoneyInput value={collected} onChange={setCollected} required />
            </Field>
          )}
          <button disabled={busy}>{t('Delivered')}</button>
        </form>
      )}
      {isOpen && shipment.status === 'OnTheWay' && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            report({ report: 'Failed', reason })
          }}
        >
          <Field label={t('Or: why did it fail?')} error={fieldError(error, 'reason')}>
            <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} placeholder={t('Nobody at home')} />
          </Field>
          <button className="secondary" disabled={busy}>
            {t('The delivery failed')}
          </button>
        </form>
      )}
      {isOpen && shipment.status === 'Failed' && (
        <>
          <p>
            <button type="button" className="secondary" disabled={busy} onClick={() => report({ report: 'TryAgain' })}>
              {t('The carrier tries again')}
            </button>
          </p>
          <form
            onSubmit={(e) => {
              e.preventDefault()
              back.send({ lines: order.lines.map((l) => ({ orderLineId: l.id, quantity: l.quantity, condition: conditions[l.id] ?? 'Resellable' })) })
            }}
          >
            <h3>{t('The goods are back in the shop')}</h3>
            <p className="muted">{t('Only now they go back into stock. The order is then cancelled, and money that the customer paid is owed back.')}</p>
            {back.notice}
            {order.lines.map((line) => (
              <Field key={line.id} label={[line.productName, line.options, line.serial].filter(Boolean).join(', ')}>
                <select value={conditions[line.id] ?? 'Resellable'} onChange={(e) => setConditions((all) => ({ ...all, [line.id]: e.target.value }))}>
                  <option value="Resellable">{t('Can be sold again')}</option>
                  <option value="Damaged">{t('Damaged, does not go back into stock')}</option>
                  <option value="Lost">{t('The carrier lost it')}</option>
                </select>
              </Field>
            ))}
            <button disabled={back.busy || back.unanswered}>{t('Close the delivery')}</button>
            <ErrorBox error={back.error} />
          </form>
        </>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

function RefundCard({ order, request, onChanged }: { order: Order; request: RefundRequest; onChanged: Props['onChanged'] }) {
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

const tryStates = { Open: t('Not finished'), Paid: t('Paid'), Failed: t('Did not work'), Held: t('Paid, but the gateway keeps the money back'), Abandoned: t('No result') }
const wayBack = { Waiting: t('On its way back'), Done: t('Paid back'), Refused: t('The gateway refused it') }

/** What happened at the payment gateway, and the way back for the money. */
function GatewayCard(props: Props & { payment: GatewayPayment }) {
  const { order, online, payment, onChanged } = props
  const user = useUser()
  const refunds = online.gatewayRefunds.filter((r) => r.paymentId === payment.id)
  // Comparing is enough here. The server calculates what can really go back.
  const most = Number(payment.refundable) < Number(online.owed) ? payment.refundable : online.owed
  const [amount, setAmount] = useState(most)
  const { busy, error, unanswered, notice, send } = useOrderRequest('online refund', '/gateway-refunds', props)
  const decision = useSensitiveAction()
  const decide = (id: string, isPaidBack: boolean) =>
    void decision.run(async () => onChanged(await api.post<Order>(`/gateway-refunds/${id}/decide`, { isPaidBack })))
  const canRefund = payment.status === 'Paid' && most !== '0' && refunds.every((r) => r.status !== 'Waiting') && can(user, 'ApproveRefunds')
  return (
    <section className="card">
      <h3>
        {payment.gateway}: {tryStates[payment.status]}
      </h3>
      <p>
        {formatMoney(payment.status === 'Paid' ? payment.receivedAmount : payment.amount, order.currency)}, {formatTime(payment.startedAt)}
        {payment.number && <>{t(', number {number}', { number: payment.number })}</>}
      </p>
      {payment.detail && <p className="muted">{payment.detail}</p>}
      {refunds.map((refund) => (
        <div key={refund.id}>
          <p>
            {t('{span} {amount}, asked for by', { span: <span className="state" data-tone={refund.status === 'Done' ? 'good' : refund.needsPerson || refund.status === 'Refused' ? 'bad' : 'wait'}>
              {wayBack[refund.status]}
            </span>, amount: formatMoney(refund.amount, order.currency) })}{' '}<ActorName actor={refund.requestedBy} />, {formatTime(refund.requestedAt)}
          </p>
          {refund.detail && <p className="muted">{refund.detail}</p>}
          {refund.needsPerson && can(user, 'ApproveRefunds') && (
            <p>
              <button type="button" className="secondary" disabled={decision.busy} onClick={() => decide(refund.id, true)}>
                {t('The portal shows that it was paid back')}
              </button>{' '}
              <button type="button" className="secondary" disabled={decision.busy} onClick={() => decide(refund.id, false)}>
                {t('It was not paid back')}
              </button>
            </p>
          )}
        </div>
      ))}
      <ErrorBox error={decision.error} />
      {decision.dialog}
      {notice}
      {canRefund && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            send({ paymentId: payment.id, amount })
          }}
        >
          <Field label={t('Pay back the way it came')} error={fieldError(error, 'amount')}>
            <MoneyInput value={amount} onChange={setAmount} required />
          </Field>
          <button disabled={busy || unanswered}>{t('Pay back with {gateway}', { gateway: payment.gateway })}</button>
          <ErrorBox error={error} />
        </form>
      )}
    </section>
  )
}

function RefundForm(props: Props) {
  const { order, online } = props
  const [amount, setAmount] = useState(online.owed)
  const [destination, setDestination] = useState('')
  const { busy, error, unanswered, notice, send } = useOrderRequest('refund', '/refund-requests', props)
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        send({ orderId: order.id, amount, destination })
      }}
    >
      <h3>{t('The shop owes the customer {owed}', { owed: formatMoney(online.owed, order.currency) })}</h3>
      {notice}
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

function CancelForm({ order, onChanged }: Props) {
  const [reason, setReason] = useState('')
  const { busy, error, run } = useAction()
  return (
    <details>
      <summary>{t('Cancel this order')}</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/cancel`, { reason })))
        }}
      >
        <Field label={t('Reason. The customer sees it')} error={fieldError(error, 'reason')}>
          <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} />
        </Field>
        <button disabled={busy}>{t('Cancel the order')}</button>
        <ErrorBox error={error} />
      </form>
    </details>
  )
}

function KeepCard({ order, online, onChanged }: Props) {
  const { busy, error, run } = useAction()
  return (
    <section className="card">
      <h3>{t('Is this order real?')}</h3>
      <p>{t('Nobody has paid for it. Without a decision it ends {confirmBefore}, and its goods are free again.', { confirmBefore: formatTime(online.confirmBefore!) })}</p>
      <button type="button" disabled={busy} onClick={() => void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/keep`)))}>
        {t('Keep it')}
      </button>
      <ErrorBox error={error} />
    </section>
  )
}

/** Everything that people do with an order from the web shop. */
export function OnlineWork(props: Props) {
  const { order, online, onChanged } = props
  const user = useUser()
  const removal = useSensitiveAction()
  const { contact } = online
  const isPacked = order.fulfillmentStatus !== 'Unfulfilled'
  const isOpen = order.status === 'Confirmed'
  const waitsForMoney = online.payment !== 'OnReceipt' && online.due !== '0'
  const manages = can(user, 'ManageOnlineOrders')
  // Money goes back the way it came. After a refusal, it can go to a bank account.
  const canUseBank = !online.gatewayPayments.some((p) => p.refundable !== '0' && !online.gatewayRefunds.some((r) => r.paymentId === p.id && r.status === 'Refused'))
  return (
    <>
      <h2>{t('Customer')}</h2>
      <dl>
        <dt>{t('Name')}</dt>
        <dd>{contact.name}</dd>
        {!contact.isRemoved && (
          <>
            <dt>{t('Phone')}</dt>
            <dd>{contact.isMasked ? contact.phone : <a href={`tel:${contact.phone}`}>{contact.phone}</a>}</dd>
          </>
        )}
        {contact.email && (
          <>
            <dt>{t('Email')}</dt>
            <dd>{contact.email}</dd>
          </>
        )}
        {contact.address && (
          <>
            <dt>{t('Address')}</dt>
            <dd className="lines">{contact.address}</dd>
          </>
        )}
        {contact.note && (
          <>
            <dt>{t('Note')}</dt>
            <dd className="lines">{contact.note}</dd>
          </>
        )}
        <dt>{t('Wants')}</dt>
        <dd>
          {online.delivery === 'Pickup' ? t('To pick it up') : `${t('Delivery')}${online.deliveryFee === '0' ? '' : `, ${formatMoney(online.deliveryFee, order.currency)}`}`};{' '}
          {{ BankTransfer: t('pays by bank transfer'), Online: t('pays online'), OnReceipt: t('pays on receipt') }[online.payment]}
        </dd>
        {isOpen && online.due !== '0' && (
          <>
            <dt>{t('Still to pay')}</dt>
            <dd>
              {formatMoney(online.due, order.currency)}
              {online.payBefore && ' ' + t('until {payBefore}', { payBefore: formatTime(online.payBefore) })}
            </dd>
          </>
        )}
        {online.cancelReason && (
          <>
            <dt>{t('Cancelled because')}</dt>
            <dd>{online.cancelReason}</dd>
          </>
        )}
      </dl>
      {contact.isMasked && !contact.isRemoved && <p className="muted">{t('Your role does not show the full contact details.')}</p>}
      <div className="columns">
        {online.confirmBefore && manages && <KeepCard {...props} />}
        {isOpen && !isPacked && !waitsForMoney && manages && (online.delivery === 'Delivery' ? <SendForm {...props} /> : <HandOverForm {...props} />)}
        {online.shipments.map((shipment) => (
          <ShipmentCard key={shipment.id} {...props} shipment={shipment} />
        ))}
        {can(user, 'ConfirmPayments') && online.payment === 'BankTransfer' && (
          <details open={waitsForMoney}>
            <summary>{waitsForMoney ? t('Did the money arrive?') : t('More money arrived')}</summary>
            <TransferForm key={online.due} {...props} />
          </details>
        )}
        {online.gatewayPayments.map((payment) => (
          <GatewayCard key={`${payment.id} ${online.owed} ${online.gatewayRefunds.length}`} {...props} payment={payment} />
        ))}
        {online.owed !== '0' && canUseBank && can(user, 'ConfirmPayments') && <RefundForm key={`${online.owed} ${online.refundRequests.length}`} {...props} />}
        {online.refundRequests.map((request) => (
          <RefundCard key={request.id} order={order} request={request} onChanged={onChanged} />
        ))}
      </div>
      {isOpen && !isPacked && manages && <CancelForm {...props} />}
      {!isOpen && !contact.isRemoved && can(user, 'ViewContacts') && (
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
      )}
    </>
  )
}
