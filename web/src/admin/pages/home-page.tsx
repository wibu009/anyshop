import { Sign } from '../sign'
import { can, useUser } from '../../features/account/user-context'
import { useTill } from '../../features/offline/use-till'
import { nextStep } from '../../features/online/next-step'
import type { OnlineOrderSummary } from '../../features/online/types'
import type { OrderSummary } from '../../features/orders/types'
import type { CashShiftSummary } from '../../features/payments/types'
import { formatDay, periods } from '../../features/reports/period'
import type { SalesReport } from '../../features/reports/types'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, formatTime, shopCurrency } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'

function greeting() {
  const hour = new Date().getHours()
  return hour < 5 ? 'Still up' : hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening'
}

/** What the shop earned today, next to the two weeks before. */
function Earned({ today }: { today: string }) {
  const { from } = periods.find(([name]) => name === 'Last 30 days')![1](today)
  const { data } = useLoad<SalesReport>(`/reports/sales?from=${from}&to=${today}`)
  const days = data?.days.slice(-14) ?? []
  const now = days.at(-1)
  const most = Math.max(1, ...days.map((d) => Number(d.figures.net)))
  const lastWeek = days.at(-8)
  const change = now && lastWeek && Number(lastWeek.figures.net) > 0 ? Math.round((Number(now.figures.net) / Number(lastWeek.figures.net) - 1) * 100) : undefined
  return (
    <section className="earned" aria-label="Sales today">
      <div>
        <h2>Net sales today</h2>
        <strong>{now ? formatMoney(now.figures.net, shopCurrency()) : '…'}</strong>
        <p>
          {now ? `${now.figures.orders} ${now.figures.orders === 1 ? 'order' : 'orders'}` : ' '}
          {now?.figures.profit != null && `, ${formatMoney(now.figures.profit, shopCurrency())} gross profit`}
          {change !== undefined && <span className="change">{change >= 0 ? `+${change}` : `−${-change}`}% against {formatDay(lastWeek!.day, { weekday: 'long' })} last week</span>}
        </p>
      </div>
      <div className="spark" aria-hidden="true">
        {days.map((d) => (
          <span key={d.day} title={`${formatDay(d.day)}: ${formatMoney(d.figures.net, shopCurrency())}`} style={{ height: `${Math.max(3, (Number(d.figures.net) / most) * 100)}%` }} />
        ))}
      </div>
      <a href="#/reports">
        All reports <Sign name="arrow" />
      </a>
    </section>
  )
}

function Earnings() {
  const { data, error } = useLoad<SalesReport>('/reports/sales')
  if (error) return <ErrorBox error={error} />
  return data ? <Earned today={data.today} /> : <section className="earned" aria-busy="true" />
}

interface Task {
  count: number
  text: string
  href: string
  isUrgent?: boolean
  room: string
}

function OnlineTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<OnlineOrderSummary[]>('/online-orders?open=true')
  const steps = data?.map(nextStep) ?? []
  const urgent = steps.filter(([, tone]) => tone === 'bad').length
  const waiting = steps.filter(([text, tone]) => tone === 'wait' && text.startsWith('Pack')).length
  return show([
    { count: urgent, text: urgent === 1 ? 'online order has a problem' : 'online orders have a problem', href: 'online-orders', isUrgent: true, room: 'online' },
    { count: waiting, text: waiting === 1 ? 'order to pack' : 'orders to pack', href: 'online-orders', room: 'online' },
  ])
}

function OfflineTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<unknown[]>('/offline-sales?open=true')
  const count = data?.length ?? 0
  return show([{ count, text: count === 1 ? 'offline sale to look at' : 'offline sales to look at', href: 'offline-sales', isUrgent: true, room: 'counter' }])
}

function ReorderTasks({ show }: { show: (tasks: Task[]) => React.ReactNode }) {
  const { data } = useLoad<{ suggestions: { status: string }[]; moreOpen: number }>('/reorder-suggestions')
  const open = (data?.suggestions.filter((s) => s.status === 'Open').length ?? 0) + (data?.moreOpen ?? 0)
  const accepted = data?.suggestions.filter((s) => s.status === 'Accepted').length ?? 0
  return show([
    { count: open, text: open === 1 ? 'suggestion to reorder' : 'suggestions to reorder', href: 'reorder', room: 'goods' },
    { count: accepted, text: accepted === 1 ? 'product to order at the supplier' : 'products to order at the supplier', href: 'reorder', room: 'goods' },
  ])
}

const showTasks = (tasks: Task[]) =>
  tasks
    .filter((t) => t.count > 0)
    .map((t) => (
      <li key={t.text} className={`tint-${t.room}`}>
        <a href={`#/${t.href}`} data-urgent={t.isUrgent}>
          <strong>{t.count}</strong> <span>{t.text}</span> <Sign name="arrow" />
        </a>
      </li>
    ))

function Recent() {
  const { data } = useLoad<OrderSummary[]>('/orders')
  if (!data?.length) return null
  return (
    <section aria-label="Last orders">
      <h2>
        Last orders <a href="#/orders">All</a>
      </h2>
      <ul className="feed">
        {data.slice(0, 9).map((order) => (
          <li key={order.id}>
            <a href={`#/orders/${order.id}`}>
              <span className="dot" data-channel={order.channel} aria-hidden="true" />
              <span>
                {order.number}
                <small>
                  {order.channel === 'Online' ? 'Web shop' : 'Counter'}, {formatTime(order.createdAt)}
                </small>
              </span>
              <strong>{formatMoney(order.total, order.currency)}</strong>
            </a>
          </li>
        ))}
      </ul>
    </section>
  )
}

function Shifts() {
  const { data } = useLoad<CashShiftSummary[]>('/cash-shifts?open=true')
  if (!data) return null
  return (
    <li className="tint-counter">
      <a href="#/cash">
        <strong>{data.length}</strong>
        <span>{data.length === 0 ? 'cash shifts are open' : `open: ${data.map((s) => s.register).join(', ')}`}</span>
        <Sign name="arrow" />
      </a>
    </li>
  )
}

/** The first page: how the day goes, and what somebody has to do. */
export function HomePage() {
  const user = useUser()
  const till = useTill()
  const isPerson = user.type === 'Human'
  const actions: [href: string, sign: string, text: string, isShown: boolean, room: string][] = [
    ['sell', 'scan', 'New sale', can(user, 'Sell'), 'counter'],
    ['receive', 'box', 'Receive goods', can(user, 'ReceiveGoods'), 'goods'],
    ['new-product', 'plus', 'New product', can(user, 'ManageProducts'), 'people'],
    ['design', 'spark', 'Design the shop', can(user, 'PrepareConfiguration'), 'shop'],
  ]
  return (
    <div className="home">
      <h1>
        {greeting()}, {user.name.split('@')[0]}
      </h1>
      {can(user, 'ViewReports') && <Earnings />}
      <ul className="quick">
        {actions
          .filter(([, , , isShown]) => isShown)
          .map(([href, sign, text, , room]) => (
            <li key={href} className={`tint-${room}`}>
              <a href={`#/${href}`}>
                <Sign name={sign} />
                {text}
              </a>
            </li>
          ))}
      </ul>
      <section aria-label="To do">
        <h2>To do</h2>
        <ul className="tasks">
          {till.sales.length > 0 && showTasks([{ count: till.sales.length, text: 'sales in this browser are not sent yet', href: 'till', isUrgent: true, room: 'counter' }])}
          {can(user, 'ManageOnlineOrders', 'ConfirmPayments', 'ApproveRefunds') && <OnlineTasks show={showTasks} />}
          {can(user, 'ReviewOfflineSales') && isPerson && <OfflineTasks show={showTasks} />}
          {can(user, 'ReceiveGoods') && <ReorderTasks show={showTasks} />}
          {can(user, 'ManageCash') && <Shifts />}
        </ul>
        <p className="muted all-done">Nothing else needs you.</p>
      </section>
      {can(user, 'Sell', 'TakeReturns', 'ViewOrders') && <Recent />}
    </div>
  )
}
