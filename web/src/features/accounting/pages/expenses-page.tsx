import { useState } from 'react'
import type { Expenses } from '../types'
import { lastPeriods } from '../book-period'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

const kinds: Record<string, string> = {
  Rent: t('Rent'), Wages: t('Wages'), Utilities: t('Electricity, water, internet'), Transport: t('Transport'), Marketing: t('Advertising'), Supplies: t('Bags, paper and other supplies'), Repairs: t('Repairs'), Fees: t('Fees'),
  Taxes: t('Taxes that are a cost, such as for the shop sign'), PaidTaxes: t('Income tax and VAT that you paid (no cost)'), Other: t('Something else'),
}
const payers: Record<string, string> = { Bank: t('The bank account of the shop'), Drawer: t('Cash from a drawer'), Owner: t('The owner, privately') }

const empty = { kind: 'Rent', text: '', partner: '', document: '', total: '', taxRate: '', paidFrom: 'Bank' }

/** What the shop paid for other things than goods. */
export function ExpensesPage() {
  // The day of the shop. This computer can be in another time zone.
  const today = useLoad<Expenses>('/expenses').data?.today ?? ''
  const months = today ? lastPeriods('month', today, 13) : []
  const [month, setMonth] = useState(0)
  const period = months[month]
  const expenses = useLoad<Expenses>(period ? `/expenses?from=${period.from}&to=${period.to}` : '/expenses')
  const [chosenDay, setDay] = useState<string>()
  const day = chosenDay ?? today
  const [entry, setEntry] = useState(empty)
  // Kept until the expense has arrived, so sending it again after an error does not write it twice.
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  const set = (field: keyof typeof empty) => (e: { target: { value: string } }) => setEntry((now) => ({ ...now, [field]: e.target.value }))
  return (
    <>
      <h1>{t('Expenses')}</h1>
      <p className="muted">{t('What you paid for other things than goods, such as rent and electricity. Goods count when you receive them. It all ends up in the {link}.', { link: <a href="#/books">{t('books')}</a> })}</p>
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const { partner, document, taxRate, ...rest } = entry
            await api.post('/expenses', { id, day, ...rest, ...(partner && { partner }), ...(document && { document }), ...(taxRate && { taxRate }) })
            setId(crypto.randomUUID())
            setEntry({ ...empty, kind: entry.kind, paidFrom: entry.paidFrom })
            await expenses.reload()
          })
        }}
      >
        <div className="expense-form">
          <Field label={t('Day on the document')} error={fieldError(error, 'day')}>
            <input type="date" value={day} max={today} onChange={(e) => setDay(e.target.value)} required />
          </Field>
          <Field label={t('What for')} error={fieldError(error, 'kind')}>
            <select value={entry.kind} onChange={set('kind')}>
              {Object.entries(kinds).map(([key, name]) => (
                <option key={key} value={key}>
                  {name}
                </option>
              ))}
            </select>
          </Field>
          <Field label={t('Description')} error={fieldError(error, 'text')}>
            <input value={entry.text} onChange={set('text')} maxLength={200} required placeholder={t('Rent for December')} />
          </Field>
          <Field label={t('Amount, with tax')} error={fieldError(error, 'total')}>
            <MoneyInput value={entry.total} onChange={(total) => setEntry((now) => ({ ...now, total }))} required />
          </Field>
          <Field label={t('Tax rate in % (optional)')} error={fieldError(error, 'taxRate')}>
            <input type="number" min={0} max={100} step="any" value={entry.taxRate} onChange={set('taxRate')} placeholder="0" />
          </Field>
          <Field label={t('Paid from')} error={fieldError(error, 'paidFrom')}>
            <select value={entry.paidFrom} onChange={set('paidFrom')}>
              {Object.entries(payers).map(([key, name]) => (
                <option key={key} value={key}>
                  {name}
                </option>
              ))}
            </select>
          </Field>
          <Field label={t('Paid to (optional)')} error={fieldError(error, 'partner')}>
            <input value={entry.partner} onChange={set('partner')} maxLength={200} />
          </Field>
          <Field label={t('Number of the invoice (optional)')} error={fieldError(error, 'document')}>
            <input value={entry.document} onChange={set('document')} maxLength={60} />
          </Field>
        </div>
        {entry.paidFrom === 'Drawer' && <p className="muted">{t('Take the cash out of the drawer on the page “Cash shifts”, too. The cash book gets it from there.')}</p>}
        <button disabled={busy}>{t('Write it down')}</button>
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
      <ErrorBox error={expenses.error} />
      {expenses.data?.expenses.length === 0 && <p>{t('Nobody wrote anything down for this month.')}</p>}
      {expenses.data && expenses.data.expenses.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Day')}</th>
                <th>{t('What for')}</th>
                <th>{t('Paid to')}</th>
                <th className="number">{t('Tax')}</th>
                <th className="number">{t('Amount')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {expenses.data.expenses.map((e) => (
                <tr key={e.id}>
                  <td>{e.day}</td>
                  <td>
                    {e.text}
                    <div className="muted">
                      {kinds[e.kind] ?? e.kind}
                      {e.reversesId && t(', reverses another entry')}
                      {e.isReversed && t(', reversed')}
                    </div>
                  </td>
                  <td>
                    {e.partner}
                    {e.document && <div className="muted">{e.document}</div>}
                  </td>
                  <td className="number">
                    {formatMoney(e.tax)}
                    {e.taxRate !== '0' && <div className="muted">{formatNumber(e.taxRate)}%</div>}
                  </td>
                  <td className="number">{formatMoney(e.total, shopCurrency())}</td>
                  <td>
                    {!e.reversesId && !e.isReversed && (
                      <button
                        type="button"
                        className="plain"
                        disabled={busy}
                        aria-label={t('Reverse {text}', { text: e.text })}
                        onClick={() => {
                          const reason = prompt(t('What was wrong? The entry stays, and another one takes it back.'))
                          if (reason?.trim())
                            void run(async () => {
                              await api.post(`/expenses/${e.id}/reverse`, { id: crypto.randomUUID(), reason })
                              await expenses.reload()
                            })
                        }}
                      >
                        {t('Reverse')}
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
