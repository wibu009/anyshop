import { useState } from 'react'
import type { OwedDeliveryCash } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { addAmounts } from '../../../shared/lib/amounts'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'

/** Customers paid the carrier. Until the carrier pays it out, it owes the money to the shop. */
export function DeliveryCashPage() {
  const owed = useLoad<OwedDeliveryCash[]>('/delivery-cash')
  const [chosen, setChosen] = useState<string[]>([])
  const [received, setReceived] = useState('')
  const [note, setNote] = useState('')
  // The same ID until the server says yes, so a lost answer never counts twice.
  const [id, setId] = useState(() => crypto.randomUUID())
  const [isSaved, setIsSaved] = useState(false)
  const { busy, error, run } = useAction()
  const payments = owed.data?.filter((p) => chosen.includes(p.paymentId)) ?? []
  const expected = addAmounts(payments.map((p) => p.amount))
  return (
    <>
      <h1>Money from carriers</h1>
      <p className="muted">Customers paid these orders to the carrier. Choose the ones that a payout covers, and enter what arrived.</p>
      <ErrorBox error={owed.error} />
      {isSaved && (
        <div className="success" role="status">
          The payout is recorded.
        </div>
      )}
      {owed.data?.length === 0 && <p>No carrier owes the shop money.</p>}
      {owed.data && owed.data.length > 0 && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            setIsSaved(false)
            void run(async () => {
              await api.post<void>('/delivery-cash/settle', { id, paymentIds: chosen, received, ...(note.trim() && { note }) })
              setId(crypto.randomUUID())
              setChosen([])
              setReceived('')
              setNote('')
              setIsSaved(true)
              await owed.reload()
            })
          }}
        >
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th />
                  <th>Order</th>
                  <th>Carrier</th>
                  <th>Paid by the customer</th>
                  <th className="number">Amount</th>
                </tr>
              </thead>
              <tbody>
                {owed.data.map((p) => (
                  <tr key={p.paymentId}>
                    <td>
                      <input
                        type="checkbox"
                        aria-label={`Payout covers ${p.number}`}
                        checked={chosen.includes(p.paymentId)}
                        onChange={(e) => setChosen((all) => (e.target.checked ? [...all, p.paymentId] : all.filter((x) => x !== p.paymentId)))}
                      />
                    </td>
                    <td>
                      <a href={`#/orders/${p.orderId}`}>{p.number}</a>
                    </td>
                    <td>
                      {p.carrier} {p.trackingCode && <span className="muted">{p.trackingCode}</span>}
                    </td>
                    <td>{formatTime(p.collectedAt)}</td>
                    <td className="number">{formatMoney(p.amount, p.currency)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {payments.length > 0 && (
            <div className="card">
              <p className="total">{formatMoney(expected, shopCurrency())}</p>
              <Field label="What arrived at the shop" error={fieldError(error, 'received')}>
                <MoneyInput value={received} onChange={setReceived} required />
              </Field>
              <Field label="Note, for example the fee of the carrier" error={fieldError(error, 'note')}>
                <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={200} />
              </Field>
              <button disabled={busy}>Record the payout</button>
              <ErrorBox error={error} />
            </div>
          )}
        </form>
      )}
    </>
  )
}
