import { useState } from 'react'
import { DrawerSelect, useDrawers } from '../../accounting/drawers'
import { ReverseMove } from '../../accounting/reverse-move'
import type { Decimal } from '../../../shared/api/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface SupplierAccount {
  id: string
  name: string
  /** The day of the shop. */
  today: string
  /** Negative if the supplier owes money to the shop. */
  owed: Decimal
  entries: { id: string; kind: 'Receipt' | 'Return' | 'Payment'; day: string; document: string | null; text: string | null; paidFrom: string | null; change: Decimal; balance: Decimal; canReverse: boolean }[]
}

const kinds = { Receipt: t('Goods received'), Return: t('Goods sent back'), Payment: t('Payment') }
const sources: Record<string, string> = { Bank: t('Bank account'), Drawer: t('Cash from a drawer'), Owner: t('The owner, privately') }
const positive = (amount: Decimal) => amount.replace(/^-/, '')

function PayForm({ account, onDone }: { account: SupplierAccount; onDone: () => Promise<void> }) {
  const theyOwe = account.owed.startsWith('-')
  const [kind, setKind] = useState(theyOwe ? 'SupplierRefund' : 'SupplierPayment')
  const [amount, setAmount] = useState(account.owed === '0' ? '' : positive(account.owed))
  const [paidFrom, setPaidFrom] = useState('Bank')
  const [chosenDrawer, setDrawer] = useState('')
  const [chosenDay, setDay] = useState('')
  const [document, setDocument] = useState('')
  const drawers = useDrawers()
  // The name has the supplier in it, so a payment without an answer never looks like one to somebody else.
  const payment = useSafeSubmit<object, void>(`payment to supplier ${account.id}`, '/money/moves')
  const { busy, error } = payment
  const isCash = paidFrom === 'Drawer'
  const day = isCash ? account.today : chosenDay || account.today
  const drawer = chosenDrawer || (drawers.data?.length === 1 ? drawers.data[0]!.id : '')
  const done = () => void onDone()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void payment.submit({ ...(!isCash && { day }), kind, amount, paidFrom, supplierId: account.id, ...(isCash && { cashShiftId: drawer }), ...(document.trim() && { document }) }, done)
      }}
    >
      <h2>{t('Write a payment down')}</h2>
      {payment.unanswered && <UnansweredNotice what={t('payment')} onRetry={() => void payment.retry(done)} onDiscard={payment.discard} />}
      <Field label={t('Who paid')} error={fieldError(error, 'kind')}>
        <select value={kind} onChange={(e) => setKind(e.target.value)}>
          <option value="SupplierPayment">{t('We paid the supplier')}</option>
          <option value="SupplierRefund">{t('The supplier paid us back')}</option>
        </select>
      </Field>
      <Field label={t('Amount')} error={fieldError(error, 'amount')}>
        <MoneyInput value={amount} onChange={setAmount} required />
      </Field>
      <Field label={kind === 'SupplierPayment' ? t('Paid from') : t('Where the money is now')} error={fieldError(error, 'paidFrom')}>
        <select value={paidFrom} onChange={(e) => setPaidFrom(e.target.value)}>
          {Object.entries(sources).map(([key, name]) => (
            <option key={key} value={key}>
              {name}
            </option>
          ))}
        </select>
      </Field>
      {isCash ? (
        <DrawerSelect drawers={drawers} value={drawer} onChange={setDrawer} error={fieldError(error, 'cashShiftId')} />
      ) : (
        <Field label={t('Day')} error={fieldError(error, 'day')}>
          <input type="date" value={day} max={account.today} onChange={(e) => setDay(e.target.value)} required />
        </Field>
      )}
      <Field label={t('Number of the transfer or receipt (optional)')} error={fieldError(error, 'document')}>
        <input value={document} onChange={(e) => setDocument(e.target.value)} maxLength={100} />
      </Field>
      <button disabled={busy || payment.unanswered}>{t('Write it down')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** Everything between the shop and one supplier. */
export function SupplierPage({ id }: { id: string }) {
  const { data: account, error, reload } = useLoad<SupplierAccount>(`/suppliers/${id}/account`)
  if (!account) return <ErrorBox error={error} />
  const theyOwe = account.owed.startsWith('-')
  return (
    <>
      <h1>{account.name}</h1>
      <p className="total">
        {account.owed === '0'
          ? t('Nobody owes anything.')
          : theyOwe
            ? t('The supplier owes us {amount}', { amount: formatMoney(positive(account.owed), shopCurrency()) })
            : t('We owe {amount}', { amount: formatMoney(account.owed, shopCurrency()) })}
      </p>
      <p className="muted">{t('Only goods count for which somebody wrote down how they are paid.')}</p>
      <PayForm key={`${account.owed} ${account.entries.length}`} account={account} onDone={reload} />
      {account.entries.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Day')}</th>
                <th>{t('What happened')}</th>
                <th className="number">{t('Amount')}</th>
                <th className="number">{t('We owe')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {account.entries.map((e) => (
                <tr key={`${e.kind} ${e.id}`}>
                  <td>{e.day}</td>
                  <td>
                    {kinds[e.kind]}
                    <div className="muted">{[e.document, e.text, e.paidFrom && (sources[e.paidFrom] ?? e.paidFrom)].filter(Boolean).join(', ')}</div>
                  </td>
                  <td className="number">{formatMoney(e.change)}</td>
                  <td className="number">{formatMoney(e.balance)}</td>
                  <td>{e.canReverse && <ReverseMove path={`/money/moves/${e.id}/reverse`} name={kinds[e.kind]} movesCash={e.paidFrom === 'Drawer'} onDone={reload} />}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
