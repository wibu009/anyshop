import { useState } from 'react'
import { ColumnChart, type Column } from '../column-chart'
import { formatDay, periods, type Period } from '../period'
import type { LastSales, MoneyReport, SalesReport, StockReport } from '../types'
import type { Location } from '../../inventory/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { addAmounts } from '../../../shared/lib/amounts'
import { downloadCsv } from '../../../shared/lib/csv'
import { formatMoney, formatNumber, formatSheetTime, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'

const kinds = { sales: 'Sales', money: 'Money', stock: 'Stock' } as const
type Kind = keyof typeof kinds

const methods: Record<string, string> = { Cash: 'Cash', BankTransfer: 'Bank transfer', CashOnDelivery: 'Collected by carriers', Gateway: 'Payment gateway' }

function Figure({ name, value, note }: { name: string; value: string; note?: string }) {
  return (
    <div className="figure">
      <span>{name}</span>
      <strong>{value}</strong>
      {note && <small className="muted">{note}</small>}
    </div>
  )
}

/** One column for each day, or for each month if there are many days. */
function toColumns(days: SalesReport['days']): Column[] {
  if (days.length <= 62) {
    return days.map(({ day, figures }) => ({
      key: day, label: formatDay(day, { day: 'numeric', month: 'short' }), title: formatDay(day), value: Number(figures.net), text: formatMoney(figures.net, shopCurrency()),
    }))
  }
  const months = [...new Set(days.map((d) => d.day.slice(0, 7)))]
  return months.map((month) => {
    const net = addSigned(days.filter((d) => d.day.startsWith(month)).map((d) => d.figures.net))
    return {
      key: month, label: formatDay(`${month}-01`, { month: 'short' }), title: formatDay(`${month}-01`, { month: 'long', year: 'numeric' }), value: Number(net),
      text: formatMoney(net, shopCurrency()),
    }
  })
}

/** A day can be negative if more came back than was sold. */
function addSigned(amounts: string[]) {
  const [plus, minus] = [addAmounts(amounts.filter((a) => !a.startsWith('-'))), addAmounts(amounts.filter((a) => a.startsWith('-')).map((a) => a.slice(1)))]
  const digits = Math.max(plus.split('.')[1]?.length ?? 0, minus.split('.')[1]?.length ?? 0)
  const units = (text: string) => BigInt((text.split('.')[0] ?? '0') + (text.split('.')[1] ?? '').padEnd(digits, '0'))
  const difference = units(plus) - units(minus)
  const text = String(difference < 0n ? -difference : difference).padStart(digits + 1, '0')
  return (difference < 0n ? '-' : '') + (digits === 0 ? text : `${text.slice(0, -digits)}.${text.slice(-digits)}`)
}

function Sales({ query }: { query: string }) {
  const { data, error } = useLoad<SalesReport>(`/reports/sales${query}`)
  if (!data) return error ? <ErrorBox error={error} /> : <p>Loading…</p>
  const { total } = data
  const money = (value: string) => formatMoney(value, shopCurrency())
  const seesProfit = total.profit !== null
  const name = `${data.from} to ${data.to}`
  return (
    <>
      <ErrorBox error={error} />
      <div className="figures">
        <Figure name="Net sales" value={money(total.net)} note="Without tax and returns" />
        {total.profit !== null && <Figure name="Gross profit" value={money(total.profit)} note={`The goods cost ${money(total.cost!)}`} />}
        <Figure name="Orders" value={formatNumber(String(total.orders))} />
        <Figure name="Came back" value={money(total.returned)} />
        <Figure name="Discounts" value={money(total.discounts)} />
        <Figure name="Tax" value={money(total.tax)} />
        {total.deliveryFees !== '0' && <Figure name="Delivery fees" value={money(total.deliveryFees)} note="Not in the net sales" />}
      </div>
      {data.days.length > 1 && data.days.some((d) => d.figures.net !== '0') && <ColumnChart title={`Net sales by ${data.days.length > 62 ? 'month' : 'day'}`} columns={toColumns(data.days)} />}
      <h2>Best products</h2>
      {data.products.length === 0 && <p>Nothing was sold in this time.</p>}
      {data.products.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Product</th>
                  <th className="number">Sold</th>
                  <th className="number">Net sales</th>
                  {seesProfit && <th className="number">Gross profit</th>}
                </tr>
              </thead>
              <tbody>
                {data.products.slice(0, 100).map((p) => (
                  <tr key={p.variantId}>
                    <td>
                      {p.name}
                      <div className="muted">{p.sku}</div>
                    </td>
                    <td className="number">{formatNumber(p.quantity)}</td>
                    <td className="number">{formatMoney(p.net)}</td>
                    {seesProfit && <td className="number">{formatMoney(p.profit!)}</td>}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.products.length > 100 && <p className="muted">{data.products.length - 100} more are in the download.</p>}
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv(`Products ${name}`, [
                ['Product', 'SKU', 'Sold', 'Net sales', ...(seesProfit ? ['Gross profit'] : [])],
                ...data.products.map((p) => [p.name, p.sku, p.quantity, p.net, ...(seesProfit ? [p.profit] : [])]),
              ])
            }
          >
            Download products
          </button>
        </>
      )}
      <h2>Day by day</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Day</th>
              <th className="number">Orders</th>
              <th className="number">Sold</th>
              <th className="number">Came back</th>
              <th className="number">Tax</th>
              <th className="number">Net sales</th>
              {seesProfit && <th className="number">Gross profit</th>}
            </tr>
          </thead>
          <tbody>
            {data.days.toReversed().map(({ day, figures }) => (
              <tr key={day}>
                <td>{formatDay(day)}</td>
                <td className="number">{figures.orders}</td>
                <td className="number">{formatMoney(figures.sold)}</td>
                <td className="number">{formatMoney(figures.returned)}</td>
                <td className="number">{formatMoney(figures.tax)}</td>
                <td className="number">{formatMoney(figures.net)}</td>
                {seesProfit && <td className="number">{formatMoney(figures.profit!)}</td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <button
        type="button"
        className="secondary"
        onClick={() =>
          downloadCsv(`Sales ${name}`, [
            ['Day', 'Orders', 'Sold', 'Came back', 'Tax', 'Net sales', 'Discounts', 'Delivery fees', ...(seesProfit ? ['Cost', 'Gross profit'] : [])],
            ...data.days.map(({ day, figures: f }) => [
              day, f.orders, f.sold, f.returned, f.tax, f.net, f.discounts, f.deliveryFees, ...(seesProfit ? [f.cost, f.profit] : []),
            ]),
          ])
        }
      >
        Download days
      </button>
      <p className="muted">A sale counts on the day the customer got the goods, and a return on the day it came back. The day begins as the shop has set it on the page “Shop settings”.</p>
    </>
  )
}

function Money({ query, name, locations }: { query: string; name: string; locations?: Location[] }) {
  const { data, error } = useLoad<MoneyReport>(`/reports/money${query}`)
  if (!data) return error ? <ErrorBox error={error} /> : <p>Loading…</p>
  return (
    <>
      <ErrorBox error={error} />
      <h2>Received and paid back</h2>
      {data.methods === null && <p className="muted">Payments belong to the whole shop. Choose all locations to see them, if you work at all of them.</p>}
      {data.methods?.length === 0 && <p>No money moved in this time.</p>}
      {data.methods && data.methods.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>How</th>
                  <th className="number">Received</th>
                  <th className="number">Paid back</th>
                </tr>
              </thead>
              <tbody>
                {data.methods.map((m) => (
                  <tr key={m.method}>
                    <td>{methods[m.method] ?? m.method}</td>
                    <td className="number">{formatMoney(m.received)}</td>
                    <td className="number">{formatMoney(m.paidBack)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv(`Money ${name}`, [['How', 'Received', 'Paid back'], ...data.methods!.map((m) => [methods[m.method] ?? m.method, m.received, m.paidBack])])
            }
          >
            Download money
          </button>
        </>
      )}
      <h2>Closed cash shifts</h2>
      {data.shifts.length === 0 && <p>No shift was closed in this time.</p>}
      {data.shifts.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Closed</th>
                  <th>Register</th>
                  <th className="number">Expected</th>
                  <th className="number">Counted</th>
                  <th className="number">Difference</th>
                </tr>
              </thead>
              <tbody>
                {data.shifts.map((s) => (
                  <tr key={s.id}>
                    <td>{formatTime(s.closedAt)}</td>
                    <td>
                      {s.register}
                      <div className="muted">{locations?.find((l) => l.id === s.locationId)?.name}</div>
                    </td>
                    <td className="number">{formatMoney(s.expected)}</td>
                    <td className="number">{formatMoney(s.counted)}</td>
                    <td className="number">{formatMoney(s.difference)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv(`Cash shifts ${name}`, [
                ['Closed', 'Location', 'Register', 'Expected', 'Counted', 'Difference'],
                ...data.shifts.map((s) => [formatSheetTime(s.closedAt), locations?.find((l) => l.id === s.locationId)?.name ?? '', s.register, s.expected, s.counted, s.difference]),
              ])
            }
          >
            Download shifts
          </button>
        </>
      )}
    </>
  )
}

const daysSince = (time: string) => Math.floor((Date.now() - new Date(time).getTime()) / 86_400_000)

function Stock({ query }: { query: string }) {
  const { data, error: stockError } = useLoad<StockReport>(`/reports/stock${query}`)
  const sales = useLoad<LastSales>(`/reports/last-sales${query}`)
  const [slowDays, setSlowDays] = useState('')
  const error = stockError ?? sales.error
  if (!data || !sales.data) return error ? <ErrorBox error={error} /> : <p>Loading…</p>
  const seesValue = data.value !== null
  const lastSales = new Map(sales.data.map((s) => [s.variantId, s.at]))
  // Something that arrived last week is not slow yet.
  const isSlow = (p: StockReport['products'][number]) => {
    const last = [lastSales.get(p.variantId), p.lastReceivedAt].filter((time) => time != null)
    return Number(p.onHand) > 0 && last.length > 0 && last.every((time) => daysSince(time) >= Number(slowDays))
  }
  const products = slowDays ? data.products.filter(isSlow) : data.products
  return (
    <>
      <ErrorBox error={error} />
      <div className="figures">
        {data.value !== null && <Figure name="Value of the stock" value={formatMoney(data.value, shopCurrency())} note="At what the goods cost" />}
        <Figure name="Products in stock" value={formatNumber(String(data.products.filter((p) => Number(p.onHand) > 0).length))} />
      </div>
      <div className="row">
        <Field label="Show">
          <select value={slowDays} onChange={(e) => setSlowDays(e.target.value)}>
            <option value="">Everything in stock</option>
            {[30, 60, 90, 180].map((days) => (
              <option key={days} value={days}>
                Not sold for {days} days
              </option>
            ))}
          </select>
        </Field>
      </div>
      {products.length === 0 && <p>{slowDays ? 'Everything was sold in this time.' : 'Nothing is in stock.'}</p>}
      {products.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Product</th>
                  <th className="number">In stock</th>
                  <th className="number">Reserved</th>
                  {seesValue && <th className="number">Value</th>}
                  <th>Last sold</th>
                </tr>
              </thead>
              <tbody>
                {products.slice(0, 500).map((p) => (
                  <tr key={p.variantId}>
                    <td>
                      {p.name}
                      <div className="muted">{p.sku}</div>
                    </td>
                    <td className="number">{formatNumber(p.onHand)}</td>
                    <td className="number">{formatNumber(p.reserved)}</td>
                    {seesValue && <td className="number">{formatMoney(p.value!)}</td>}
                    <td>{lastSales.has(p.variantId) ? formatTime(lastSales.get(p.variantId)!) : 'Never'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {products.length > 500 && <p className="muted">{products.length - 500} more are in the download.</p>}
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv('Stock', [
                ['Product', 'SKU', 'In stock', 'Reserved', ...(seesValue ? ['Value'] : []), 'Last sold'],
                ...products.map((p) => [p.name, p.sku, p.onHand, p.reserved, ...(seesValue ? [p.value] : []), lastSales.has(p.variantId) ? formatSheetTime(lastSales.get(p.variantId)!) : null]),
              ])
            }
          >
            Download stock
          </button>
        </>
      )}
    </>
  )
}

/** Asks the server which day it is in the shop, because that can be another one than on this computer. */
export function ReportsPage() {
  const start = useLoad<SalesReport>('/reports/sales')
  const locations = useLoad<Location[]>('/locations')
  const [kind, setKind] = useState<Kind>('sales')
  const [chosen, setChosen] = useState<Period>()
  const [locationId, setLocationId] = useState('')
  const today = start.data?.today
  if (!today) return start.error ? <ErrorBox error={start.error} /> : <p>Loading…</p>
  const period = chosen ?? { from: today, to: today }
  const preset = periods.find(([, of]) => of(today).from === period.from && of(today).to === period.to)?.[0] ?? ''
  const query = `?${new URLSearchParams({ ...(kind !== 'stock' && period), ...(locationId && { locationId }) })}`
  const isValid = period.from !== '' && period.to !== '' && period.from <= period.to
  return (
    <>
      <h1>Reports</h1>
      <div className="row">
        <Field label="Report">
          <select value={kind} onChange={(e) => setKind(e.target.value as Kind)}>
            {Object.entries(kinds).map(([key, name]) => (
              <option key={key} value={key}>
                {name}
              </option>
            ))}
          </select>
        </Field>
        {kind !== 'stock' && (
          <>
            <Field label="Time">
              <select value={preset} onChange={(e) => setChosen(periods.find(([name]) => name === e.target.value)?.[1](today))}>
                {preset === '' && <option value="">Other days</option>}
                {periods.map(([name]) => (
                  <option key={name}>{name}</option>
                ))}
              </select>
            </Field>
            <Field label="First day">
              <input type="date" value={period.from} onChange={(e) => setChosen({ ...period, from: e.target.value })} />
            </Field>
            <Field label="Last day">
              <input type="date" value={period.to} onChange={(e) => setChosen({ ...period, to: e.target.value })} />
            </Field>
          </>
        )}
        {locations.data && locations.data.length > 1 && (
          <Field label="Location">
            <select value={locationId} onChange={(e) => setLocationId(e.target.value)}>
              <option value="">All</option>
              {locations.data.map((l) => (
                <option key={l.id} value={l.id}>
                  {l.name}
                </option>
              ))}
            </select>
          </Field>
        )}
      </div>
      {!isValid && kind !== 'stock' && <p className="muted">Choose a first day and a last day that is not before it.</p>}
      {kind === 'stock' && <Stock key={query} query={query} />}
      {kind === 'sales' && isValid && <Sales key={query} query={query} />}
      {kind === 'money' && isValid && <Money key={query} query={query} name={`${period.from} to ${period.to}`} locations={locations.data} />}
    </>
  )
}
