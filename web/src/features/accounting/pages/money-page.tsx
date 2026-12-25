import { useState } from 'react'
import { lastPeriods } from '../book-period'
import { DrawerSelect, useDrawers } from '../drawers'
import { ReverseMove } from '../reverse-move'
import { accountNames, type Money, type MoneyMove } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, shopCurrency } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

const kinds: Record<string, [name: string, help: string]> = {
  CashToBank: [t('Cash went to the bank'), t('The drawer holds less, and the bank account more.')],
  BankToCash: [t('Cash came from the bank'), t('For example change for the drawer.')],
  GatewayPayout: [t('A payment gateway paid out'), t('Enter what customers paid, and the fee that the gateway kept. The bank account gets the rest, and the fee is an expense.')],
  MoneyIn: [t('Other money came to the bank'), t('It is no revenue, for example from the owner, a loan, or what was on the account before you began with AnyShop.')],
  MoneyOut: [t('Other money left the bank'), t('It is no cost, for example for the owner, or to pay a loan back.')],
}
const others: Record<string, string> = { SupplierPayment: t('Paid to a supplier'), SupplierRefund: t('A supplier paid back') }
const payers: Record<string, string> = { Bank: t('bank account'), Drawer: t('drawer'), Owner: t('the owner, privately') }
const nameOf = (move: MoneyMove) => kinds[move.kind]?.[0] ?? others[move.kind] ?? move.kind

const empty = { kind: 'CashToBank', amount: '', fee: '', text: '', document: '' }

/** What is on every account, and money that went from one to another. */
export function MoneyPage() {
  const first = useLoad<Money>('/money')
  const today = first.data?.today ?? ''
  const months = today ? lastPeriods('month', today, 13) : []
  const [month, setMonth] = useState(0)
  const period = months[month]
  const money = useLoad<Money>(period ? `/money?from=${period.from}&to=${period.to}` : '/money')
  const drawers = useDrawers()
  const [entry, setEntry] = useState(empty)
  const [chosenDay, setDay] = useState('')
  const [chosenDrawer, setDrawer] = useState('')
  const move = useSafeSubmit<object, void>('money move', '/money/moves')
  const { busy, error } = move
  const set = (field: keyof typeof empty) => (e: { target: { value: string } }) => setEntry((now) => ({ ...now, [field]: e.target.value }))
  const movesCash = entry.kind === 'CashToBank' || entry.kind === 'BankToCash'
  const isOther = entry.kind === 'MoneyIn' || entry.kind === 'MoneyOut'
  // Cash moves now. Only the bank can be earlier.
  const day = movesCash ? today : chosenDay || today
  const drawer = chosenDrawer || (drawers.data?.length === 1 ? drawers.data[0]!.id : '')
  const reload = async () => void (await Promise.all([money.reload(), drawers.reload()]))
  const done = () => {
    setEntry({ ...empty, kind: entry.kind })
    void reload()
  }
  return (
    <>
      <h1>{t('Money')}</h1>
      <p className="muted">{t('What should be on every account now. Compare the bank with its statement: what is missing here is what nobody wrote down yet.')}</p>
      <ErrorBox error={first.error ?? money.error} />
      {money.data && (
        <dl className="balances">
          {money.data.balances.map((b) => (
            <div key={b.account} className="card">
              <dt>{accountNames[b.account] ?? b.account}</dt>
              <dd>{formatMoney(b.amount, shopCurrency())}</dd>
            </div>
          ))}
        </dl>
      )}
      {money.data && money.data.debts.length > 0 && (
        <ul>
          {money.data.debts.map((d) => (
            <li key={d.kind}>
              {d.kind === 'CustomersOwe'
                ? t('{link} still have to pay {amount}.', { link: <a href="#/customers">{t('Customers')}</a>, amount: formatMoney(d.amount, shopCurrency()) })
                : d.kind === 'ShopOwesGiftCards'
                ? t('Customers have {amount} on {link} that they did not spend yet.', { link: <a href="#/gift-cards">{t('gift cards')}</a>, amount: formatMoney(d.amount, shopCurrency()) })
                : t('The shop still has to pay {amount} to its {link}.', { link: <a href="#/suppliers">{t('suppliers')}</a>, amount: formatMoney(d.amount, shopCurrency()) })}
            </li>
          ))}
        </ul>
      )}
      <h2>{t('Money that moved')}</h2>
      <p className="muted">{t('Sales, refunds and expenses are here already. Pay suppliers on the page {link}.', { link: <a href="#/suppliers">{t('Suppliers')}</a> })}</p>
      {move.unanswered && <UnansweredNotice what={t('entry about money')} onRetry={() => void move.retry(done)} onDiscard={move.discard} />}
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          const { kind, amount, fee, text, document } = entry
          void move.submit(
            { ...(!movesCash && { day }), kind, amount, ...(kind === 'GatewayPayout' && fee && { fee }), ...(movesCash && { cashShiftId: drawer }), ...(text.trim() && { text }), ...(document.trim() && { document }) },
            done,
          )
        }}
      >
        <div className="expense-form">
          <Field label={t('What happened')} error={fieldError(error, 'kind')}>
            <select value={entry.kind} onChange={set('kind')}>
              {Object.entries(kinds).map(([key, [name]]) => (
                <option key={key} value={key}>
                  {name}
                </option>
              ))}
            </select>
          </Field>
          <Field label={entry.kind === 'GatewayPayout' ? t('What customers paid, with the fee') : t('Amount')} error={fieldError(error, 'amount')}>
            <MoneyInput value={entry.amount} onChange={(amount) => setEntry((now) => ({ ...now, amount }))} required />
          </Field>
          {entry.kind === 'GatewayPayout' && (
            <Field label={t('Fee that the gateway kept')} error={fieldError(error, 'fee')}>
              <MoneyInput value={entry.fee} onChange={(fee) => setEntry((now) => ({ ...now, fee }))} />
            </Field>
          )}
          {movesCash ? (
            <DrawerSelect drawers={drawers} value={drawer} onChange={setDrawer} error={fieldError(error, 'cashShiftId')} />
          ) : (
            <Field label={t('Day in the statement of the bank')} error={fieldError(error, 'day')}>
              <input type="date" value={day} max={today} onChange={(e) => setDay(e.target.value)} required />
            </Field>
          )}
          <Field label={isOther ? t('Description') : t('Description (optional)')} error={fieldError(error, 'text')}>
            <input value={entry.text} onChange={set('text')} maxLength={200} required={isOther} />
          </Field>
          <Field label={t('Number in the statement (optional)')} error={fieldError(error, 'document')}>
            <input value={entry.document} onChange={set('document')} maxLength={100} />
          </Field>
        </div>
        <p className="muted">{kinds[entry.kind]![1]}</p>
        <button disabled={busy || move.unanswered || !today}>{t('Write it down')}</button>
        <ErrorBox error={error} />
      </form>
      <div className="expense-month">
        <Field label={t('Month')}>
          <select value={month} onChange={(e) => setMonth(Number(e.target.value))}>
            {months.map((m, i) => (
              <option key={m.name} value={i}>
                {m.name}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {money.data?.moves.length === 0 && <p>{t('Nobody wrote anything down for this month.')}</p>}
      {money.data && money.data.moves.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Day')}</th>
                <th>{t('What happened')}</th>
                <th>{t('By')}</th>
                <th className="number">{t('Amount')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {money.data.moves.map((m) => (
                <tr key={m.id}>
                  <td>{m.day}</td>
                  <td>
                    {nameOf(m)}
                    {m.partner && `: ${m.partner}`}
                    <div className="muted">
                      {[m.text, m.document, m.paidFrom && (payers[m.paidFrom] ?? m.paidFrom), m.reversesId && t('reverses another entry'), m.isReversed && t('reversed')].filter(Boolean).join(', ')}
                    </div>
                  </td>
                  <td>
                    <ActorName actor={m.actor} />
                  </td>
                  <td className="number">
                    {formatMoney(m.amount, shopCurrency())}
                    {m.fee !== '0' && <div className="muted">{t('fee {fee}', { fee: formatMoney(m.fee) })}</div>}
                  </td>
                  <td>{!m.reversesId && !m.isReversed && <ReverseMove path={`/money/moves/${m.id}/reverse`} name={nameOf(m)} movesCash={m.movesCash} onDone={reload} />}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
