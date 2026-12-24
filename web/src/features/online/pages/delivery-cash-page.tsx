import { useState } from 'react'
import type { OwedDeliveryCash, Settlement } from '../types'
import type { CashShiftSummary } from '../../payments/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { addAmounts } from '../../../shared/lib/amounts'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

/** Customers paid the carrier. Until the carrier pays it out, it owes the money to the shop. */
export function DeliveryCashPage() {
  const owed = useLoad<OwedDeliveryCash[]>('/delivery-cash')
  const [chosen, setChosen] = useState<string[]>([])
  const [received, setReceived] = useState('')
  const [note, setNote] = useState('')
  const [isSaved, setIsSaved] = useState(false)
  const shifts = useLoad<CashShiftSummary[]>('/cash-shifts?open=true').data
  const [chosenShift, setShift] = useState<string>()
  const settlements = useLoad<Settlement[]>('/delivery-cash/settlements')
  const payout = useSafeSubmit<object, void>('payout', '/delivery-cash/settle')
  const { busy, error } = payout
  const payments = owed.data?.filter((p) => chosen.includes(p.paymentId)) ?? []
  // Our own people bring the cash back to the shop, and a carrier sends it to the bank.
  const usual = payments.length > 0 && payments.every((p) => p.carrier === 'Own delivery') ? (shifts?.[0]?.id ?? '') : ''
  const cashShiftId = chosenShift ?? usual
  const expected = addAmounts(payments.map((p) => p.amount))
  const done = () => {
    setChosen([])
    setReceived('')
    setNote('')
    setShift(undefined)
    setIsSaved(true)
    void owed.reload()
    void settlements.reload()
  }
  return (
    <>
      <h1>{t('Money from carriers')}</h1>
      <p className="muted">{t('Customers paid these orders to the carrier. Choose the ones that a payout covers, and enter what arrived.')}</p>
      <ErrorBox error={owed.error} />
      {payout.unanswered && <UnansweredNotice what={t('payout')} onRetry={() => void payout.retry(done)} onDiscard={payout.discard} />}
      {isSaved && (
        <div className="success" role="status">
          {t('The payout is recorded.')}
        </div>
      )}
      {owed.data?.length === 0 && <p>{t('No carrier owes the shop money.')}</p>}
      {owed.data && owed.data.length > 0 && (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            setIsSaved(false)
            void payout.submit({ paymentIds: chosen, received, ...(note.trim() && { note }), ...(cashShiftId && { cashShiftId }) }, done)
          }}
        >
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th />
                  <th>{t('Order')}</th>
                  <th>{t('Carrier')}</th>
                  <th>{t('Paid by the customer')}</th>
                  <th className="number">{t('Amount')}</th>
                </tr>
              </thead>
              <tbody>
                {owed.data.map((p) => (
                  <tr key={p.paymentId}>
                    <td>
                      <input
                        type="checkbox"
                        aria-label={t('Payout covers {number}', { number: p.number })}
                        checked={chosen.includes(p.paymentId)}
                        onChange={(e) => setChosen((all) => (e.target.checked ? [...all, p.paymentId] : all.filter((x) => x !== p.paymentId)))}
                      />
                    </td>
                    <td>
                      <a href={`#/orders/${p.orderId}`}>{p.number}</a>
                    </td>
                    <td>
                      {p.carrier === 'Own delivery' ? t('Our own delivery') : p.carrier} {p.trackingCode && <span className="muted">{p.trackingCode}</span>}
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
              <Field label={t('What arrived at the shop')} error={fieldError(error, 'received')}>
                <MoneyInput value={received} onChange={setReceived} required />
              </Field>
              {shifts && shifts.length > 0 && (
                <Field label={t('Where the money is now')}>
                  <select value={cashShiftId} onChange={(e) => setShift(e.target.value)}>
                    <option value="">{t('On the bank account')}</option>
                    {shifts.map((s) => (
                      <option key={s.id} value={s.id}>
                        {t('In the drawer {register}', { register: s.register })}
                      </option>
                    ))}
                  </select>
                </Field>
              )}
              <Field label={t('Why, if it is another amount. For example the fee of the carrier')} error={fieldError(error, 'note')}>
                <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={200} />
              </Field>
              <button disabled={busy || payout.unanswered}>{t('Record the payout')}</button>
              <ErrorBox error={error} />
            </div>
          )}
        </form>
      )}

      {settlements.data && settlements.data.length > 0 && (
        <>
          <h2>{t('Payouts')}</h2>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Time')}</th>
                  <th className="number">{t('Orders')}</th>
                  <th className="number">{t('Customers paid')}</th>
                  <th className="number">{t('Arrived')}</th>
                  <th>{t('Note')}</th>
                  <th>{t('By')}</th>
                </tr>
              </thead>
              <tbody>
                {settlements.data.map((s) => (
                  <tr key={s.id}>
                    <td>{formatTime(s.createdAt)}</td>
                    <td className="number">{s.payments}</td>
                    <td className="number">{formatMoney(s.expected)}</td>
                    <td className="number">{formatMoney(s.received)}</td>
                    <td>{s.note}</td>
                    <td>
                      <ActorName actor={s.actor} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  )
}
