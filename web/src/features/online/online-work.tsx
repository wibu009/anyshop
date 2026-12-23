import { useState } from 'react'
import type { OnlineOrder, RefundRequest, Shipment } from './types'
import { useSensitiveAction } from '../account/use-sensitive-action'
import { can, useUser } from '../account/user-context'
import type { Order } from '../orders/types'
import { ShiftSelect, useShift } from '../payments/shift-select'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'

interface Props {
  order: Order
  online: OnlineOrder
  onChanged: (order: Order) => void
}

const shipmentStates = { OnTheWay: 'On the way', Delivered: 'Delivered', Failed: 'Delivery failed, on the way back', CameBack: 'Back in the shop' }

/** Every form keeps one ID until the server says yes, so sending it again never does something twice. */
function useOnce() {
  const [id, setId] = useState(() => crypto.randomUUID())
  return { id, next: () => setId(crypto.randomUUID()) }
}

function TransferForm({ order, online, onChanged }: Props) {
  const once = useOnce()
  const [amount, setAmount] = useState(online.due === '0' ? '' : online.due)
  const [reference, setReference] = useState('')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          onChanged(await api.post<Order>('/bank-transfers', { id: once.id, orderId: order.id, amount, ...(reference.trim() && { reference }) }))
          once.next()
          setAmount('')
          setReference('')
        })
      }}
    >
      <h3>Money arrived on the bank account</h3>
      <p className="muted">Only what you see on the account, even if it is too much or too little.</p>
      <Field label="Amount" error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label="Reference of the bank (optional)" error={fieldError(error, 'reference')}>
        <input value={reference} onChange={(e) => setReference(e.target.value)} maxLength={200} />
      </Field>
      <button disabled={busy}>Record the transfer</button>
      <ErrorBox error={error} />
    </form>
  )
}

function SendForm({ order, onChanged }: Props) {
  const once = useOnce()
  const [carrier, setCarrier] = useState(localStorage.getItem('anyshop.carrier') ?? '')
  const [trackingCode, setTrackingCode] = useState('')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          const next = await api.post<Order>('/shipments', { id: once.id, orderId: order.id, carrier, ...(trackingCode.trim() && { trackingCode }) })
          localStorage.setItem('anyshop.carrier', carrier)
          onChanged(next)
        })
      }}
    >
      <h3>Send it</h3>
      <Field label="Carrier" error={fieldError(error, 'carrier')}>
        <input value={carrier} onChange={(e) => setCarrier(e.target.value)} required maxLength={100} />
      </Field>
      <Field label="Tracking code (optional)" error={fieldError(error, 'trackingCode')}>
        <input value={trackingCode} onChange={(e) => setTrackingCode(e.target.value)} maxLength={100} />
      </Field>
      <button disabled={busy}>The carrier has the goods</button>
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
      <h3>The customer is here</h3>
      {pays && (
        <>
          <p className="total">{formatMoney(online.due, order.currency)} to pay</p>
          <ShiftSelect shift={shift} />
          <Field label="Cash received (optional, shows the change)" error={fieldError(error, 'cashReceived')}>
            <MoneyInput value={cashReceived} onChange={setCashReceived} />
          </Field>
        </>
      )}
      <button disabled={busy}>{pays ? 'Take cash and hand over' : 'Hand over'}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function ShipmentCard({ order, online, shipment, onChanged }: Props & { shipment: Shipment }) {
  const user = useUser()
  const once = useOnce()
  const [reason, setReason] = useState('')
  const [damaged, setDamaged] = useState<string[]>([])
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
          Sent {formatTime(shipment.sentAt)} by <ActorName actor={shipment.actor} />
        </span>
      </p>
      {shipment.failureReason && <p>Why it failed: {shipment.failureReason}</p>}
      {isOpen && (
        <button type="button" disabled={busy} onClick={() => report({ report: 'Delivered' })}>
          {online.due !== '0' ? `Delivered, and ${formatMoney(online.due, order.currency)} paid to the carrier` : 'Delivered'}
        </button>
      )}
      {isOpen && shipment.status === 'OnTheWay' && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            report({ report: 'Failed', reason })
          }}
        >
          <Field label="Or: why did it fail?" error={fieldError(error, 'reason')}>
            <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} placeholder="Nobody at home" />
          </Field>
          <button className="secondary" disabled={busy}>
            The delivery failed
          </button>
        </form>
      )}
      {isOpen && shipment.status === 'Failed' && (
        <>
          <p>
            <button type="button" className="secondary" disabled={busy} onClick={() => report({ report: 'TryAgain' })}>
              The carrier tries again
            </button>
          </p>
          <form
            onSubmit={(e) => {
              e.preventDefault()
              void run(async () =>
                onChanged(
                  await api.post<Order>(`/shipments/${shipment.id}/came-back`, {
                    id: once.id,
                    lines: order.lines.map((l) => ({ orderLineId: l.id, quantity: l.quantity, condition: damaged.includes(l.id) ? 'Damaged' : 'Resellable' })),
                  }),
                ),
              )
            }}
          >
            <h3>The goods are back in the shop</h3>
            <p className="muted">Only now they go back into stock. Mark what is damaged. The order is then cancelled.</p>
            {order.lines.map((line) => (
              <p key={line.id}>
                <label>
                  <input
                    type="checkbox"
                    checked={damaged.includes(line.id)}
                    onChange={(e) => setDamaged((all) => (e.target.checked ? [...all, line.id] : all.filter((x) => x !== line.id)))}
                  />{' '}
                  {line.productName} is damaged
                </label>
              </p>
            ))}
            <button disabled={busy}>I have the goods</button>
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
      <h3>Refund of {formatMoney(request.amount, order.currency)}</h3>
      <p>
        {request.destination && <>To: {request.destination}. </>}
        <span className="muted">
          Asked for by <ActorName actor={request.requestedBy} />, {formatTime(request.requestedAt)}.
          {request.decidedBy && (
            <>
              {' '}
              {request.status} by <ActorName actor={request.decidedBy} />.
            </>
          )}
        </span>
      </p>
      {request.status === 'Waiting' && can(user, 'ApproveRefunds') && (
        <>
          <p className="muted">Send the money first, then approve. Someone else than the person who asked has to do it.</p>
          <button type="button" disabled={busy} onClick={() => decide('approve')}>
            Money is sent, approve
          </button>{' '}
          <button type="button" className="secondary" disabled={busy} onClick={() => decide('reject')}>
            Reject
          </button>
        </>
      )}
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}

function RefundForm({ order, online, onChanged }: Props) {
  const once = useOnce()
  const [amount, setAmount] = useState(online.owed)
  const [destination, setDestination] = useState('')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          onChanged(await api.post<Order>('/refund-requests', { id: once.id, orderId: order.id, amount, destination }))
          once.next()
          setDestination('')
        })
      }}
    >
      <h3>The shop owes the customer {formatMoney(online.owed, order.currency)}</h3>
      <Field label="Amount to pay back" error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label="Bank account of the customer" error={fieldError(error, 'destination')}>
        <input value={destination} onChange={(e) => setDestination(e.target.value)} required maxLength={300} />
      </Field>
      <button disabled={busy}>Ask for the refund</button>
      <ErrorBox error={error} />
    </form>
  )
}

function CancelForm({ order, onChanged }: Props) {
  const [reason, setReason] = useState('')
  const { busy, error, run } = useAction()
  return (
    <details>
      <summary>Cancel this order</summary>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/cancel`, { reason })))
        }}
      >
        <Field label="Reason. The customer sees it" error={fieldError(error, 'reason')}>
          <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} />
        </Field>
        <button disabled={busy}>Cancel the order</button>
        <ErrorBox error={error} />
      </form>
    </details>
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
  const waitsForMoney = online.payment === 'BankTransfer' && online.due !== '0'
  const manages = can(user, 'ManageOnlineOrders')
  return (
    <>
      <h2>Customer</h2>
      <dl>
        <dt>Name</dt>
        <dd>{contact.name}</dd>
        {!contact.isRemoved && (
          <>
            <dt>Phone</dt>
            <dd>{contact.isMasked ? contact.phone : <a href={`tel:${contact.phone}`}>{contact.phone}</a>}</dd>
          </>
        )}
        {contact.email && (
          <>
            <dt>Email</dt>
            <dd>{contact.email}</dd>
          </>
        )}
        {contact.address && (
          <>
            <dt>Address</dt>
            <dd className="lines">{contact.address}</dd>
          </>
        )}
        {contact.note && (
          <>
            <dt>Note</dt>
            <dd className="lines">{contact.note}</dd>
          </>
        )}
        <dt>Wants</dt>
        <dd>
          {online.delivery === 'Pickup' ? 'To pick it up' : `Delivery${online.deliveryFee === '0' ? '' : `, ${formatMoney(online.deliveryFee, order.currency)}`}`};{' '}
          {online.payment === 'BankTransfer' ? 'pays by bank transfer' : 'pays on receipt'}
        </dd>
        {isOpen && online.due !== '0' && (
          <>
            <dt>Still to pay</dt>
            <dd>
              {formatMoney(online.due, order.currency)}
              {online.payBefore && ` until ${formatTime(online.payBefore)}`}
            </dd>
          </>
        )}
        {online.cancelReason && (
          <>
            <dt>Cancelled because</dt>
            <dd>{online.cancelReason}</dd>
          </>
        )}
      </dl>
      {contact.isMasked && !contact.isRemoved && <p className="muted">Your role does not show the full contact details.</p>}
      <div className="columns">
        {isOpen && !isPacked && !waitsForMoney && manages && (online.delivery === 'Delivery' ? <SendForm {...props} /> : <HandOverForm {...props} />)}
        {online.shipments.map((shipment) => (
          <ShipmentCard key={shipment.id} {...props} shipment={shipment} />
        ))}
        {can(user, 'ConfirmPayments') && online.payment === 'BankTransfer' && (
          <details open={waitsForMoney}>
            <summary>{waitsForMoney ? 'Did the money arrive?' : 'More money arrived'}</summary>
            <TransferForm key={online.due} {...props} />
          </details>
        )}
        {online.owed !== '0' && can(user, 'ConfirmPayments') && <RefundForm key={online.owed} {...props} />}
        {online.refundRequests.map((request) => (
          <RefundCard key={request.id} order={order} request={request} onChanged={onChanged} />
        ))}
      </div>
      {isOpen && !isPacked && manages && <CancelForm {...props} />}
      {!isOpen && !contact.isRemoved && can(user, 'ViewContacts') && (
        <details>
          <summary>Remove the personal details</summary>
          <p className="muted">If the customer asks for it. The order and its amounts stay.</p>
          <button
            type="button"
            className="secondary"
            disabled={removal.busy}
            onClick={() =>
              confirm('Remove name, phone, address and bank account of this customer? This cannot be undone.') &&
              void removal.run(async () => onChanged(await api.post<Order>(`/online-orders/${order.id}/remove-contact`)))
            }
          >
            Remove them
          </button>
          <ErrorBox error={removal.error} />
          {removal.dialog}
        </details>
      )}
    </>
  )
}
