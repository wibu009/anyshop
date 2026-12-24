import { useState } from 'react'
import { CustomerForm } from '../customer-form'
import type { Customer } from '../types'
import type { Decimal } from '../../../shared/api/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

/** Everybody whom the shop knows, and who still has to pay. */
export function CustomersPage() {
  const [text, setText] = useState('')
  const [search, setSearch] = useState('')
  const [isOwing, setIsOwing] = useState(false)
  const { data, error, reload } = useLoad<{ due: Decimal; hasMore: boolean; customers: Customer[] }>(`/customers?owing=${isOwing}&text=${encodeURIComponent(search)}`)
  return (
    <>
      <h1>{t('Customers')}</h1>
      <p className="muted">{t('A sale needs no customer. Add one if somebody pays later, or wants to know what they bought.')}</p>
      {data && data.due !== '0' && <p className="total">{t('Customers owe {due}', { due: formatMoney(data.due, shopCurrency()) })}</p>}
      <form
        className="tools"
        onSubmit={(e) => {
          e.preventDefault()
          setSearch(text.trim())
        }}
      >
        <Field label={t('Name or phone number')}>
          <input type="search" value={text} onChange={(e) => setText(e.target.value)} maxLength={100} />
        </Field>
        <button className="secondary">{t('Search')}</button>
        <label>
          <input type="checkbox" checked={isOwing} onChange={(e) => setIsOwing(e.target.checked)} />{' '}{t('Only who has to pay')}
        </label>
      </form>
      <ErrorBox error={error} />
      {data?.customers.length === 0 && <p>{search || isOwing ? t('Nobody fits.') : t('There are no customers yet.')}</p>}
      {data && data.customers.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Name')}</th>
                <th>{t('Phone')}</th>
                <th>{t('Note')}</th>
                <th className="number">{t('Has to pay')}</th>
                <th className="number">{t('May owe')}</th>
              </tr>
            </thead>
            <tbody>
              {data.customers.map((c) => (
                <tr key={c.id}>
                  <td>
                    <a href={`#/customers/${c.id}`}>{c.name}</a>
                  </td>
                  <td>{c.phone}</td>
                  <td>{c.note}</td>
                  <td className="number">
                    {formatMoney(c.due, shopCurrency())}
                    {c.oldestUnpaidAt && <div className="muted">{t('since {day}', { day: formatTime(c.oldestUnpaidAt) })}</div>}
                  </td>
                  <td className="number">{formatMoney(c.creditLimit, shopCurrency())}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data?.hasMore && <p className="muted">{t('There are more. Search for a name or a number.')}</p>}
      <div className="card">
        <h2>{t('New customer')}</h2>
        <CustomerForm onSaved={reload} />
      </div>
    </>
  )
}
