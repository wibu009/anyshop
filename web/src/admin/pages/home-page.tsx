import { useEffect, useState, type ReactNode } from 'react'
import { Sign } from '../sign'
import { can, useUser } from '../../features/account/user-context'
import { useTill } from '../../features/offline/use-till'
import { isToPack, nextStep } from '../../features/online/next-step'
import type { OnlineOrderSummary, OwedSale } from '../../features/online/types'
import { OrderTable } from '../../features/orders/order-table'
import type { OrderSummary } from '../../features/orders/types'
import type { CashShiftSummary } from '../../features/payments/types'
import { ColumnChart } from '../../features/reports/column-chart'
import { toColumns } from '../../features/reports/columns'
import { formatDay, periods } from '../../features/reports/period'
import type { SalesReport } from '../../features/reports/types'
import { api } from '../../shared/api/client'
import type { Transfer } from '../../features/inventory/types'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, formatNumber, shopCurrency, usesMakingList } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'

/** How a figure differs from the same day of the week before, because a Saturday is not a Monday. */
function Change({ now, before, day }: { now: string; before?: string; day: string }) {
  if (!before || Number(before) <= 0) return <small className="muted">{t('Nothing to compare with')}</small>
  const change = Math.round((Number(now) / Number(before) - 1) * 100)
  return (
    <small data-tone={change > 0 ? 'good' : change < 0 ? 'bad' : undefined}>
      {change >= 0 ? `+${change}` : `−${-change}`}% <span className="muted">{t('to last {day}', { day: formatDay(day, { weekday: 'long' }) })}</span>
    </small>
  )
}

/** What the shop earned today, next to the same day a week before. */
function Figures({ now, before }: { now: SalesReport['days'][number]; before?: SalesReport['days'][number] }) {
  const figures: [name: string, key: 'net' | 'profit' | 'orders' | 'returned'][] = [[t('Net sales'), 'net'], [t('Gross profit'), 'profit'], [t('Orders'), 'orders'], [t('Came back'), 'returned']]
  return (
    <div className="figures">
      {figures.map(([name, key]) => {
        const value = now.figures[key]
        if (value === null) return null
        const text = key === 'orders' ? formatNumber(String(value)) : formatMoney(String(value), shopCurrency())
        return (
          <div key={key} className="figure">
            <span>{name}</span>
            <strong>{text}</strong>
            {key !== 'returned' && <Change now={String(value)} before={before && String(before.figures[key])} day={now.day} />}
          </div>
        )
      })}
    </div>
  )
}

function useLastDays() {
  const today = useLoad<SalesReport>('/reports/sales').data?.today
  const [days, setDays] = useState<SalesReport['days']>()
  useEffect(() => {
    if (!today) return
    const { from } = periods.find(([name]) => name === t('Last 30 days'))![1](today)
    api.get<SalesReport>(`/reports/sales?from=${from}&to=${today}`).then((report) => setDays(report.days.slice(-14)), () => undefined)
  }, [today])
  return days
}

interface Task {
  count: number
  text: string
  href: string
  isUrgent?: boolean
}

function OnlineTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<OnlineOrderSummary[]>('/online-orders?open=true')
  const steps = data?.map(nextStep) ?? []
  const urgent = steps.filter(([, tone]) => tone === 'bad').length
  const waiting = data?.filter(isToPack).length ?? 0
  return show([
    { count: urgent, text: t('Online orders with a problem'), href: 'online-orders', isUrgent: true },
    { count: waiting, text: t('Orders to pack'), href: 'online-orders' },
  ])
}

function OwedTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<OwedSale[]>('/orders/owed')
  return show([{ count: data?.length ?? 0, text: t('Counter sales with money to pay back'), href: 'online-orders' }])
}

function TransferTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<Transfer[]>('/stock-transfers?open=true')
  return show([{ count: data?.filter((x) => x.canReceive).length ?? 0, text: t('Deliveries from another location to receive'), href: 'transfers' }])
}

function OfflineTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<unknown[]>('/offline-sales?open=true')
  const count = data?.length ?? 0
  return show([{ count, text: t('Offline sales to look at'), href: 'offline-sales', isUrgent: true }])
}

function ReorderTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<{ suggestions: { status: string }[]; moreOpen: number }>('/reorder-suggestions')
  const open = (data?.suggestions.filter((s) => s.status === 'Open').length ?? 0) + (data?.moreOpen ?? 0)
  const accepted = data?.suggestions.filter((s) => s.status === 'Accepted').length ?? 0
  return show([
    { count: open, text: t('Suggestions to reorder'), href: 'reorder' },
    { count: accepted, text: t('Products to order at the supplier'), href: 'reorder' },
  ])
}

const showTasks = (tasks: Task[]) =>
  tasks
    .filter((t) => t.count > 0)
    .map((t) => (
      <li key={t.text}>
        <a href={`#/${t.href}`} data-urgent={t.isUrgent}>
          <span>{t.text}</span> <strong>{t.count}</strong> <Sign name="arrow" />
        </a>
      </li>
    ))

function Recent() {
  const { data } = useLoad<OrderSummary[]>('/orders')
  if (!data?.length) return null
  return (
    <section aria-label={t('Last orders')}>
      <h2>
        {t('Last orders {link}', { link: <a href="#/orders">{t('All orders')}</a> })}
      </h2>
      <OrderTable orders={data.slice(0, 8)} />
    </section>
  )
}

function Shifts() {
  const { data } = useLoad<CashShiftSummary[]>('/cash-shifts?open=true')
  if (!data) return null
  return (
    <li>
      <a href="#/cash">
        <span>{data.length === 0 ? t('No cash shift is open') : t('Cash shift open: {data}', { data: data.map((s) => s.register).join(', ') })}</span>
        <Sign name="arrow" />
      </a>
    </li>
  )
}

/** The first page: how the day goes, and what somebody has to do. */
export function HomePage() {
  const user = useUser()
  const seesReports = can(user, 'ViewReports')
  const actions: [href: string, text: string, isShown: boolean][] = [
    ['new-product', t('New product'), can(user, 'ManageProducts')],
    ['receive', t('Receive goods'), can(user, 'ReceiveGoods')],
    ['sell', t('New sale'), can(user, 'Sell')],
  ]
  return (
    <div className="home">
      <div className="page-head">
        <h1>{t('Today')}</h1>
        <span className="muted">{new Date().toLocaleDateString(language, { weekday: 'long', day: 'numeric', month: 'long' })}</span>
        <ul className="quick">
          {actions
            .filter(([, , isShown]) => isShown)
            .map(([href, text]) => (
              <li key={href}>
                <a className={href === 'sell' ? 'button' : 'button secondary'} href={`#/${href}`}>
                  {text}
                </a>
              </li>
            ))}
        </ul>
      </div>
      {seesReports ? <Earnings todo={<ToDo />} /> : <ToDo />}
      {can(user, 'Sell', 'TakeReturns', 'ViewOrders') && <Recent />}
    </div>
  )
}

function Earnings({ todo }: { todo: ReactNode }) {
  const days = useLastDays()
  const now = days?.at(-1)
  return (
    <>
      {now ? <Figures now={now} before={days!.at(-8)} /> : <div className="figures" aria-busy="true" style={{ minHeight: '6.25rem' }} />}
      <div className="today">
        {days ? <ColumnChart title={t('Net sales of the last 14 days')} columns={toColumns(days)} /> : <div className="chart" aria-busy="true" style={{ minHeight: '20rem' }} />}
        {todo}
      </div>
    </>
  )
}

function ToDo() {
  const user = useUser()
  const till = useTill()
  return (
    <section className="panel" aria-label={t('To do')}>
      <h2>{t('To do')}</h2>
      <ul className="tasks">
        {till.sales.length > 0 && showTasks([{ count: till.sales.length, text: t('Sales in this browser that are not sent'), href: 'till', isUrgent: true }])}
        {usesMakingList() && can(user, 'MakeOrders', 'Sell') && (
          <li>
            <a href="#/to-make">
              <span>{t('See what to make')}</span> <Sign name="arrow" />
            </a>
          </li>
        )}
        {can(user, 'ManageOnlineOrders', 'ConfirmPayments', 'ApproveRefunds') && <OnlineTasks show={showTasks} />}
        {can(user, 'ConfirmPayments', 'ApproveRefunds') && <OwedTasks show={showTasks} />}
        {can(user, 'ReviewOfflineSales') && user.type === 'Human' && <OfflineTasks show={showTasks} />}
        {can(user, 'ReceiveGoods') && <ReorderTasks show={showTasks} />}
        {can(user, 'MoveStock') && <TransferTasks show={showTasks} />}
        {can(user, 'ManageCash') && <Shifts />}
      </ul>
      <p className="muted all-done">{t('Nothing needs you right now.')}</p>
    </section>
  )
}
