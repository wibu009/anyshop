import { useState } from 'react'
import type { CashShift } from '../types'
import { useTill } from '../../offline/use-till'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'

function MoveCashForm({ shiftId, onSaved }: { shiftId: string; onSaved: () => Promise<void> }) {
  const movement = useSafeSubmit<{ cashShiftId: string; kind: string; amount: string; reason: string }, CashShift>(
    `cash movement of shift ${shiftId}`,
    '/cash-movements',
  )
  const [kind, setKind] = useState('Added')
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('')
  const done = () => {
    setAmount('')
    setReason('')
    void onSaved()
  }
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void movement.submit({ cashShiftId: shiftId, kind, amount, reason }, done)
      }}
    >
      <h3>Add or remove cash</h3>
      {movement.unanswered && (
        <UnansweredNotice what="cash movement" onRetry={() => void movement.retry(done)} onDiscard={movement.discard} />
      )}
      <Field label="Kind" error={fieldError(movement.error, 'kind')}>
        <select value={kind} onChange={(e) => setKind(e.target.value)}>
          <option value="Added">Put into the drawer</option>
          <option value="Removed">Taken out of the drawer</option>
        </select>
      </Field>
      <Field label="Amount" error={fieldError(movement.error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label="Reason" error={fieldError(movement.error, 'reason')}>
        <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} />
      </Field>
      <button disabled={movement.busy || movement.unanswered}>Save movement</button>
      <ErrorBox error={movement.error} />
    </form>
  )
}

function CloseForm({ shiftId, onSaved }: { shiftId: string; onSaved: () => Promise<void> }) {
  const { sales } = useTill()
  const [countedCash, setCountedCash] = useState('')
  const [note, setNote] = useState('')
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        if (!confirm('Close this shift? A closed shift cannot be changed any more.')) return
        void run(async () => {
          await api.post<CashShift>(`/cash-shifts/${shiftId}/close`, { countedCash, note })
          await onSaved()
        })
      }}
    >
      <h3>Close the shift</h3>
      {sales.length > 0 && (
        <p className="warning">
          This browser has sales that are not sent yet. <a href="#/till">Send them first</a>, or their cash will not belong to the shift.
        </p>
      )}
      <Field label="Counted cash" error={fieldError(error, 'countedCash')}>
        <MoneyInput value={countedCash} onChange={setCountedCash} required />
      </Field>
      <Field label="Note (optional)" error={fieldError(error, 'note')}>
        <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
      </Field>
      <button disabled={busy || sales.length > 0}>Close shift</button>
      <ErrorBox error={error} />
    </form>
  )
}

export function ShiftPage({ id }: { id: string }) {
  const { data: shift, error, reload } = useLoad<CashShift>(`/cash-shifts/${id}`)
  if (!shift) return <ErrorBox error={error} />
  const money = (value: string) => formatMoney(value, shopCurrency())
  return (
    <>
      <h1>Cash shift: {shift.register}</h1>
      <ErrorBox error={error} />
      <p>
        Opened {formatTime(shift.openedAt)} by <ActorName actor={shift.openedBy} />.
        {shift.closedAt && shift.closedBy && (
          <>
            {' '}
            Closed {formatTime(shift.closedAt)} by <ActorName actor={shift.closedBy} />.
          </>
        )}
      </p>
      <dl>
        <dt>In the drawer at the start</dt>
        <dd>{money(shift.cash.openingFloat)}</dd>
        <dt>Cash sales</dt>
        <dd>{money(shift.cash.sales)}</dd>
        <dt>Cash refunds</dt>
        <dd>{money(shift.cash.refunds)}</dd>
        <dt>Cash added</dt>
        <dd>{money(shift.cash.added)}</dd>
        <dt>Cash removed</dt>
        <dd>{money(shift.cash.removed)}</dd>
        <dt>Expected in the drawer</dt>
        <dd className="total">{money(shift.cash.expected)}</dd>
        {shift.countedCash && shift.difference && (
          <>
            <dt>Counted</dt>
            <dd>{money(shift.countedCash)}</dd>
            <dt>Difference</dt>
            <dd className="total">{money(shift.difference)}</dd>
          </>
        )}
        {shift.closingNote && (
          <>
            <dt>Note</dt>
            <dd>{shift.closingNote}</dd>
          </>
        )}
      </dl>
      {shift.movements.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Time</th>
                <th>Reason</th>
                <th className="number">Amount</th>
                <th>By</th>
              </tr>
            </thead>
            <tbody>
              {shift.movements.map((m) => (
                <tr key={m.id}>
                  <td>{formatTime(m.createdAt)}</td>
                  <td>{m.reason}</td>
                  <td className="number">
                    {m.kind === 'Added' ? '+' : '−'}
                    {formatMoney(m.amount)}
                  </td>
                  <td>
                    <ActorName actor={m.actor} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {shift.isOpen && (
        <>
          <MoveCashForm shiftId={id} onSaved={reload} />
          <CloseForm shiftId={id} onSaved={reload} />
        </>
      )}
    </>
  )
}
