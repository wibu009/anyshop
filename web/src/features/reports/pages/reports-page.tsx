import { formatQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { ColumnChart } from '../column-chart'
import { toColumns } from '../columns'
import { formatDay, periods, type Period } from '../period'
import type { LastSales, MoneyReport, SalesReport, StockReport } from '../types'
import { inTransitId, type Location } from '../../inventory/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { downloadCsv } from '../../../shared/lib/csv'
import { formatMoney, formatNumber, formatSheetTime, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

const kinds = { sales: t('Sales'), money: t('Money'), stock: t('Stock') } as const
type Kind = keyof typeof kinds

const methods: Record<string, string> = { Cash: t('Cash'), BankTransfer: t('Bank transfer'), CashOnDelivery: t('Collected by carriers'), Gateway: t('Payment gateway') }

function Figure({ name, value, note }: { name: string; value: string; note?: string }) {
  return (
    <div className="figure">
      <span>{name}</span>
      <strong>{value}</strong>
      {note && <small className="muted">{note}</small>}
    </div>
  )
}

function Sales({ query }: { query: string }) {
  const { data, error } = useLoad<SalesReport>(`/reports/sales${query}`)
  if (!data) return error ? <ErrorBox error={error} /> : <p>{t('Loading…')}</p>
  const { total } = data
  const money = (value: string) => formatMoney(value, shopCurrency())
  const seesProfit = total.profit !== null
  const name = t('{from} to {to}', { from: data.from, to: data.to })
  return (
    <>
      <ErrorBox error={error} />
      <div className="figures">
        <Figure name={t('Net sales')} value={money(total.net)} note={t('Without tax and returns')} />
        {total.profit !== null && <Figure name={t('Gross profit')} value={money(total.profit)} note={t('The goods cost {cost}', { cost: money(total.cost!) })} />}
        <Figure name={t('Orders')} value={formatNumber(String(total.orders))} />
        <Figure name={t('Came back')} value={money(total.returned)} />
        <Figure name={t('Discounts')} value={money(total.discounts)} />
        <Figure name={t('Tax')} value={money(total.tax)} />
        {total.deliveryFees !== '0' && <Figure name={t('Delivery fees')} value={money(total.deliveryFees)} note={t('Not in the net sales')} />}
      </div>
      {data.days.length > 1 && data.days.some((d) => d.figures.net !== '0') && <ColumnChart title={t('Net sales by {part}', { part: data.days.length > 62 ? t('month') : t('day') })} columns={toColumns(data.days)} />}
      <h2>{t('Best products')}</h2>
      {data.products.length === 0 && <p>{t('Nothing was sold in this time.')}</p>}
      {data.products.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Product')}</th>
                  <th className="number">{t('Sold')}</th>
                  <th className="number">{t('Net sales')}</th>
                  {seesProfit && <th className="number">{t('Gross profit')}</th>}
                </tr>
              </thead>
              <tbody>
                {data.products.slice(0, 100).map((p) => (
                  <tr key={p.variantId}>
                    <td>
                      {p.name}
                      <div className="muted">{p.sku}</div>
                    </td>
                    <td className="number">{formatQuantity(p.quantity)}</td>
                    <td className="number">{formatMoney(p.net)}</td>
                    {seesProfit && <td className="number">{formatMoney(p.profit!)}</td>}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.products.length > 100 && <p className="muted">{t('{products} more are in the download.', { products: data.products.length - 100 })}</p>}
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv(t('Products {name}', { name }), [
                [t('Product'), 'SKU', t('Sold'), t('Net sales'), ...(seesProfit ? [t('Gross profit')] : [])],
                ...data.products.map((p) => [p.name, p.sku, p.quantity, p.net, ...(seesProfit ? [p.profit] : [])]),
              ])
            }
          >
            {t('Download products')}
          </button>
        </>
      )}
      <h2>{t('Day by day')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Day')}</th>
              <th className="number">{t('Orders')}</th>
              <th className="number">{t('Sold')}</th>
              <th className="number">{t('Came back')}</th>
              <th className="number">{t('Tax')}</th>
              <th className="number">{t('Net sales')}</th>
              {seesProfit && <th className="number">{t('Gross profit')}</th>}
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
          downloadCsv(t('Sales {name}', { name }), [
            [t('Day'), t('Orders'), t('Sold'), t('Came back'), t('Tax'), t('Net sales'), t('Discounts'), t('Delivery fees'), ...(seesProfit ? [t('Cost'), t('Gross profit')] : [])],
            ...data.days.map(({ day, figures: f }) => [
              day, f.orders, f.sold, f.returned, f.tax, f.net, f.discounts, f.deliveryFees, ...(seesProfit ? [f.cost, f.profit] : []),
            ]),
          ])
        }
      >
        {t('Download days')}
      </button>
      <p className="muted">{t('A sale counts on the day the customer got the goods, and a return on the day it came back. The day begins as the shop has set it on the page “Shop settings”.')}</p>
    </>
  )
}

function Money({ query, name, locations }: { query: string; name: string; locations?: Location[] }) {
  const { data, error } = useLoad<MoneyReport>(`/reports/money${query}`)
  if (!data) return error ? <ErrorBox error={error} /> : <p>{t('Loading…')}</p>
  return (
    <>
      <ErrorBox error={error} />
      <h2>{t('Received and paid back')}</h2>
      {data.methods === null && <p className="muted">{t('Payments belong to the whole shop. Choose all locations to see them, if you work at all of them.')}</p>}
      {data.methods?.length === 0 && <p>{t('No money moved in this time.')}</p>}
      {data.methods && data.methods.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('How')}</th>
                  <th className="number">{t('Received')}</th>
                  <th className="number">{t('Paid back')}</th>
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
              downloadCsv(t('Money {name}', { name }), [[t('How'), t('Received'), t('Paid back')], ...data.methods!.map((m) => [methods[m.method] ?? m.method, m.received, m.paidBack])])
            }
          >
            {t('Download money')}
          </button>
        </>
      )}
      {data.giftCards && <p className="muted">{t('Gift cards: sold for {sold}, and {spent} of them spent. What they paid is not in the table, because the money came in when they were sold.', { sold: formatMoney(data.giftCards.sold), spent: formatMoney(data.giftCards.spent) })}</p>}
      <h2>{t('Closed cash shifts')}</h2>
      {data.shifts.length === 0 && <p>{t('No shift was closed in this time.')}</p>}
      {data.shifts.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Closed')}</th>
                  <th>{t('Register')}</th>
                  <th className="number">{t('Expected')}</th>
                  <th className="number">{t('Counted')}</th>
                  <th className="number">{t('Difference')}</th>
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
              downloadCsv(t('Cash shifts {name}', { name }), [
                [t('Closed'), t('Location'), t('Register'), t('Expected'), t('Counted'), t('Difference')],
                ...data.shifts.map((s) => [formatSheetTime(s.closedAt), locations?.find((l) => l.id === s.locationId)?.name ?? '', s.register, s.expected, s.counted, s.difference]),
              ])
            }
          >
            {t('Download shifts')}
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
  if (!data || !sales.data) return error ? <ErrorBox error={error} /> : <p>{t('Loading…')}</p>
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
        {data.value !== null && <Figure name={t('Value of the stock')} value={formatMoney(data.value, shopCurrency())} note={t('At what the goods cost')} />}
        <Figure name={t('Products in stock')} value={formatNumber(String(data.products.filter((p) => Number(p.onHand) > 0).length))} />
      </div>
      <div className="row">
        <Field label={t('Show')}>
          <select value={slowDays} onChange={(e) => setSlowDays(e.target.value)}>
            <option value="">{t('Everything in stock')}</option>
            {[30, 60, 90, 180].map((days) => (
              <option key={days} value={days}>
                {t('Not sold for {days} days', { days })}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {products.length === 0 && <p>{slowDays ? t('Everything was sold in this time.') : t('Nothing is in stock.')}</p>}
      {products.length > 0 && (
        <>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('Product')}</th>
                  <th className="number">{t('In stock')}</th>
                  <th className="number">{t('Reserved')}</th>
                  {seesValue && <th className="number">{t('Value')}</th>}
                  <th>{t('Last sold')}</th>
                </tr>
              </thead>
              <tbody>
                {products.slice(0, 500).map((p) => (
                  <tr key={p.variantId}>
                    <td>
                      {p.name}
                      <div className="muted">{p.sku}</div>
                    </td>
                    <td className="number">{formatQuantity(p.onHand)}</td>
                    <td className="number">{formatQuantity(p.reserved)}</td>
                    {seesValue && <td className="number">{formatMoney(p.value!)}</td>}
                    <td>{lastSales.has(p.variantId) ? formatTime(lastSales.get(p.variantId)!) : t('Never')}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {products.length > 500 && <p className="muted">{t('{products} more are in the download.', { products: products.length - 500 })}</p>}
          <button
            type="button"
            className="secondary"
            onClick={() =>
              downloadCsv(t('Stock'), [
                [t('Product'), 'SKU', t('In stock'), t('Reserved'), ...(seesValue ? [t('Value')] : []), t('Last sold')],
                ...products.map((p) => [p.name, p.sku, p.onHand, p.reserved, ...(seesValue ? [p.value] : []), lastSales.has(p.variantId) ? formatSheetTime(lastSales.get(p.variantId)!) : null]),
              ])
            }
          >
            {t('Download stock')}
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
  if (!today) return start.error ? <ErrorBox error={start.error} /> : <p>{t('Loading…')}</p>
  const period = chosen ?? { from: today, to: today }
  const preset = periods.find(([, of]) => of(today).from === period.from && of(today).to === period.to)?.[0] ?? ''
  const query = `?${new URLSearchParams({ ...(kind !== 'stock' && period), ...(locationId && { locationId }) })}`
  const isValid = period.from !== '' && period.to !== '' && period.from <= period.to
  return (
    <>
      <h1>{t('Reports')}</h1>
      <div className="row">
        <Field label={t('Report')}>
          <select value={kind} onChange={(e) => (setKind(e.target.value as Kind), setLocationId((id) => (id === inTransitId ? '' : id)))}>
            {Object.entries(kinds).map(([key, name]) => (
              <option key={key} value={key}>
                {name}
              </option>
            ))}
          </select>
        </Field>
        {kind !== 'stock' && (
          <>
            <Field label={t('Time')}>
              <select value={preset} onChange={(e) => setChosen(periods.find(([name]) => name === e.target.value)?.[1](today))}>
                {preset === '' && <option value="">{t('Other days')}</option>}
                {periods.map(([name]) => (
                  <option key={name}>{name}</option>
                ))}
              </select>
            </Field>
            <Field label={t('First day')}>
              <input type="date" value={period.from} onChange={(e) => setChosen({ ...period, from: e.target.value })} />
            </Field>
            <Field label={t('Last day')}>
              <input type="date" value={period.to} onChange={(e) => setChosen({ ...period, to: e.target.value })} />
            </Field>
          </>
        )}
        {locations.data && locations.data.length > 1 && (
          <Field label={t('Location')}>
            <select value={locationId} onChange={(e) => setLocationId(e.target.value)}>
              <option value="">{t('All')}</option>
              {locations.data.map((l) => (
                <option key={l.id} value={l.id}>
                  {l.name}
                </option>
              ))}
              {kind === 'stock' && <option value={inTransitId}>{t('On the way#goods')}</option>}
            </select>
          </Field>
        )}
      </div>
      {!isValid && kind !== 'stock' && <p className="muted">{t('Choose a first day and a last day that is not before it.')}</p>}
      {kind === 'stock' && <Stock key={query} query={query} />}
      {kind === 'sales' && isValid && <Sales key={query} query={query} />}
      {kind === 'money' && isValid && <Money key={query} query={query} name={t('{from} to {to}', { from: period.from, to: period.to })} locations={locations.data} />}
    </>
  )
}
