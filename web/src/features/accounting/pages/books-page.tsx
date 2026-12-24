import { useMemo, useState } from 'react'
import { lastPeriods } from '../book-period'
import { PackEditor } from '../pack-editor'
import { accountNames, type Books, type Cell, type ClosedPeriod, type Packs } from '../types'
import { useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { download } from '../../../shared/lib/csv'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { local, readStored, store } from '../../../shared/lib/storage'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say, sayExactly } from '../../../shared/i18n/say'

const packKey = 'anyshop.books'
const sumNames: Record<string, string> = {
  'sales.net': t('Sales without tax'), 'sales.tax': t('Tax on sales'), 'sales.gross': t('Sales with tax'), 'purchases.net': t('Purchases'), 'expenses.net': t('Expenses without tax'), 'expenses.tax': t('Tax in expenses'),
  'expenses.gross': t('Expenses with tax'), 'goods.sold': t('Cost of what was sold'), 'goods.lost': t('Broken and lost goods'), 'money.in': t('Money in'), 'money.out': t('Money out'),
}

/** Such as "sales.net", "sales.net 10%" or "balance Cash". */
function nameOfChange(name: string) {
  const [sum = '', rest] = name.split(' ')
  if (sum === 'balance') return t('{part}, at the end', { part: accountNames[rest ?? ''] ?? rest })
  return `${sumNames[sum] ?? sum}${rest ? `, ${rest}` : ''}`
}

/** Columns of the ready forms with texts of AnyShop. The others have names that people typed. */
const written = new Set(['Kind', 'Description', 'Account', 'Entries'])

const show = (cell: Cell) => (cell.number === null ? cell.text : formatNumber(cell.number, 6))

function Sheet({ sheet }: { sheet: Books['sheets'][number] }) {
  return (
    <>
      {sheet.note && <p className="muted">{say(sheet.note)}</p>}
      <div className="table books-table">
        <table>
          <thead>
            <tr>
              {sheet.columns.map((column, i) => (
                <th key={i} className={sheet.totals[i]?.number === null ? undefined : 'number'}>
                  {say(column)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {sheet.rows.map((row, r) => (
              <tr key={r}>
                {row.cells.map((cell, i) => (
                  <td key={i} className={cell.number === null ? undefined : 'number'}>
                    {/* The number of the document leads to where the amount comes from. */}
                    {row.orderId && cell.text && i === row.cells.findIndex((c) => c.text && /\d/.test(c.text) && !/^\d{4}-\d\d-\d\d$/.test(c.text)) ? <a href={`#/orders/${row.orderId}`}>{cell.text}</a> : cell.text && written.has(sheet.columns[i] ?? '') ? sayExactly(cell.text) : show(cell)}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr>
              {sheet.totals.map((cell, i) => (
                <td key={i} className={cell.number === null ? undefined : 'number'}>
                  <strong>{i === 0 && cell.number === null ? t('Total') : show(cell)}</strong>
                </td>
              ))}
            </tr>
          </tfoot>
        </table>
      </div>
      {sheet.rowCount === 0 && <p>{t('Nothing happened in this time.')}</p>}
      {sheet.rowCount > sheet.rows.length && <p className="muted">{t('These are the first {rows} of {rowCount} rows. The file has all of them.', { rows: sheet.rows.length, rowCount: sheet.rowCount })}</p>}
    </>
  )
}

/** What an accountant needs, in the form that a country is used to. */
export function BooksPage() {
  const user = useUser()
  const packs = useLoad<Packs>('/books/packs')
  const periods = useLoad<ClosedPeriod[]>('/books/periods')
  const [chosen, setChosen] = useState(() => readStored<string>(local, packKey) ?? 'international')
  const [days, setDays] = useState<{ from: string; to: string }>()
  const [tab, setTab] = useState(0)
  const [isEditing, setIsEditing] = useState(false)
  const { busy, error, run } = useAction()
  const pack = packs.data?.packs.find((p) => p.key === chosen) ?? packs.data?.packs.find((p) => p.key === 'international')
  const choices = pack && packs.data ? lastPeriods(pack.period, packs.data.today) : []
  const period = days ?? choices[0]
  const books = useLoad<Books>(pack && period ? `/books?pack=${encodeURIComponent(pack.key)}&from=${period.from}&to=${period.to}` : '/books/packs?none')
  // Never the numbers of other days or another form below a new choice.
  const data = books.data && 'sheets' in books.data && books.data.from === period?.from && books.data.to === period.to && books.data.pack === pack?.name && !books.error ? books.data : undefined
  // The same for the same days, so sending it again after a lost answer is not a second closing.
  const closingId = useMemo(() => crypto.randomUUID(), [period?.from, period?.to, periods.data?.length]) // eslint-disable-line react-hooks/exhaustive-deps
  const money = (value: string) => formatMoney(value, data?.currency)
  const sheet = data?.sheets[Math.min(tab, data.sheets.length - 1)]

  if (isEditing && pack) return <PackEditor pack={pack} start={pack.definition} onCancel={() => setIsEditing(false)} />
  return (
    <>
      <h1>{t('Books')}</h1>
      <p className="muted">{t('Everything for your accountant and your tax return, as one file for Excel. Write down what you paid for other things than goods on the page {link}.', { link: <a href="#/expenses">{t('Expenses')}</a> })}</p>
      <ErrorBox error={packs.error ?? periods.error} />
      {pack && period && (
        <div className="row">
          <Field label={t('Form')}>
            <select
              value={pack.key}
              onChange={(e) => {
                setChosen(e.target.value)
                store(local, packKey, e.target.value)
                setDays(undefined)
                setTab(0)
              }}
            >
              {packs.data?.packs.map((p) => (
                <option key={p.key} value={p.key}>
                  {say(p.name)}
                  {p.isOwn ? ' ' + t('(changed by the shop)') : ''}
                </option>
              ))}
            </select>
          </Field>
          <Field label={t('Time')}>
            <select value={choices.find((c) => c.from === period.from && c.to === period.to)?.name ?? ''} onChange={(e) => setDays(choices.find((c) => c.name === e.target.value))}>
              {choices.map((c) => (
                <option key={c.name}>{c.name}</option>
              ))}
              {!choices.some((c) => c.from === period.from && c.to === period.to) && <option value="">{t('Other days')}</option>}
            </select>
          </Field>
          <Field label={t('From')}>
            <input type="date" value={period.from} max={period.to} onChange={(e) => e.target.value && setDays({ from: e.target.value, to: period.to })} />
          </Field>
          <Field label={t('To')}>
            <input type="date" value={period.to} min={period.from} onChange={(e) => e.target.value && setDays({ from: period.from, to: e.target.value })} />
          </Field>
        </div>
      )}
      {pack?.about && <p className="muted">{say(pack.about)}</p>}
      {data && (
        <>
          <div className="warning" role="note">
            <p>
              <strong>{say(data.notice)}</strong>
            </p>
            {data.localNotice && data.localNotice !== say(data.notice) && <p>{data.localNotice}</p>}
            {pack && pack.sources.length > 0 && (
              <details>
                <summary>{t('Where the form comes from')}</summary>
                <ul>
                  {pack.sources.map((source) => (
                    <li key={source}>{source}</li>
                  ))}
                </ul>
              </details>
            )}
          </div>
          {data.closed.map((closed) => (
            <div key={closed.id} className={closed.changes.length > 0 ? 'error' : 'success'} role="status">
              <p>
                {t('The books from {from} to {to} were closed on {closedAt}.{changes}', { from: closed.from, to: closed.to, closedAt: formatTime(closed.closedAt), changes: closed.changes.length > 0 && ' ' + t('Since then, something is different. Tell your accountant:') })}
              </p>
              {closed.changes.length > 0 && (
                <ul>
                  {closed.changes.map((c) => (
                    <li key={c.name}>
                      {t('{name}: {then} then, {now} now', { name: nameOfChange(c.name), then: money(c.then), now: money(c.now) })}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ))}
          <div className="tools">
            <button type="button" disabled={busy} onClick={() => void run(async () => download(t('{key} {from} to {to}.xlsx', { key: pack!.key, from: data.from, to: data.to }), await api.file('/books/file', { pack: pack!.key, from: data.from, to: data.to })))}>
              {busy ? t('Working…') : t('Download for Excel')}
            </button>
            {data.closed.length === 0 && data.to < data.today && (
              <button
                type="button"
                className="secondary"
                disabled={busy}
                onClick={() =>
                  confirm(t('Close the books from {from} to {to}? Nobody can write expenses into them any more.', { from: data.from, to: data.to })) &&
                  void run(async () => {
                    await api.post('/books/periods', { id: closingId, from: data.from, to: data.to })
                    await Promise.all([books.reload(), periods.reload()])
                  })
                }
              >
                {t('Close these books')}
              </button>
            )}
            {(user.isOwner || user.permissions.includes('PrepareConfiguration')) && (
              <button type="button" className="secondary" onClick={() => setIsEditing(true)}>
                {t('Change the form')}
              </button>
            )}
          </div>
          <ErrorBox error={error} />
          {data.figures.length > 0 && (
            <dl className="book-figures">
              {data.figures.map((figure) => (
                <div key={figure.title}>
                  <dt>
                    {say(figure.title)}
                    {figure.note && <small className="muted">{say(figure.note)}</small>}
                  </dt>
                  <dd>{money(figure.amount)}</dd>
                </div>
              ))}
            </dl>
          )}
          <div className="options" role="group" aria-label={t('Sheets')}>
            {data.sheets.map((s, i) => (
              <button key={s.title} type="button" className="secondary" aria-pressed={s === sheet} onClick={() => setTab(i)}>
                {say(s.title)}
              </button>
            ))}
          </div>
          {sheet && <Sheet sheet={sheet} />}
        </>
      )}
      {!data && (books.error ? <ErrorBox error={books.error} /> : <p>{t('Loading…')}</p>)}
      {packs.data?.unreadable.map((u) => (
        <p key={u.key} className="error">
          {t('Your own form “{key}” does not count, because this version of AnyShop cannot read it. {problem}', { key: u.key, problem: say(u.problem) })}
        </p>
      ))}
      {periods.data && periods.data.length > 0 && (
        <>
          <h2>{t('Closed books')}</h2>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Days')}</th>
                  <th>{t('Closed')}</th>
                  <th>{t('State')}</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {periods.data.map((p) => (
                  <tr key={p.id}>
                    <td>
                      {t('{from} to {to}', { from: p.from, to: p.to })}
                    </td>
                    <td>
                      {formatTime(p.closedAt)}
                      <div className="muted">{p.closedBy.name}</div>
                    </td>
                    <td>{p.openedAt ? t('Opened again by {name}: {openedWhy}', { name: p.openedBy?.name, openedWhy: p.openedWhy }) : t('Closed')}</td>
                    <td>
                      {!p.openedAt && (
                        <button
                          type="button"
                          className="plain"
                          disabled={busy}
                          onClick={() => {
                            const reason = prompt(t('Why do you open these books again? Tell your accountant, too.'))
                            if (reason?.trim())
                              void run(async () => {
                                await api.post(`/books/periods/${p.id}/open`, { reason })
                                await Promise.all([books.reload(), periods.reload()])
                              })
                          }}
                        >
                          {t('Open again')}
                        </button>
                      )}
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
