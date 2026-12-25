import { useEffect, useState } from 'react'
import { nextStep } from '../next-step'
import { sourceNames } from '../sources'
import type { OnlineOrderSummary, OwedSale } from '../types'
import { can, useUser } from '../../account/user-context'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatDay, formatMoney, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'
import { t } from '../../../shared/i18n/t'

function OrderTable({ isOpen }: { isOpen: boolean }) {
  const orders = usePages<OnlineOrderSummary>(`/online-orders?open=${isOpen}`, (o) => o.id)
  const { refresh } = orders
  // New orders arrive while the page stays open.
  useEffect(() => {
    const timer = setInterval(() => document.visibilityState === 'visible' && void refresh(), 60_000)
    return () => clearInterval(timer)
  }, [refresh])
  return (
    <>
      <ErrorBox error={orders.error} />
      {orders.items?.length === 0 && <p>{isOpen ? t('Nothing to do. New orders from the web shop appear here.') : t('There are no online orders yet.')}</p>}
      {orders.items && orders.items.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Number')}</th>
                <th>{t('Next step')}</th>
                <th>{t('Customer')}</th>
                <th>{t('Ordered')}</th>
                <th className="number">{t('Total')}</th>
              </tr>
            </thead>
            <tbody>
              {orders.items.map((order) => {
                const [step, tone] = nextStep(order)
                return (
                  <tr key={order.id}>
                    <td>
                      <a href={`#/orders/${order.id}`}>{order.number}</a>
                    </td>
                    <td>
                      <span className="state" data-tone={tone}>
                        {step}
                      </span>
                      {order.isLate && (
                        <>
                          {' '}
                          <span className="state" data-tone="bad">
                            {t('Late')}
                          </span>
                        </>
                      )}
                      {order.payBefore && <div className="muted">{t('until {payBefore}', { payBefore: formatTime(order.payBefore) })}</div>}
                      {order.arriveUntil && <div className="muted">{t('expected until {day}', { day: formatDay(order.arriveUntil) })}</div>}
                      {order.confirmBefore && <div className="muted">{t('ends {confirmBefore}', { confirmBefore: formatTime(order.confirmBefore) })}</div>}
                    </td>
                    <td>
                      {order.customer}
                      <div className="muted">{order.phone}</div>
                      {order.source !== 'Web' && <div className="muted">{sourceNames[order.source]}</div>}
                    </td>
                    <td>{formatTime(order.createdAt)}</td>
                    <td className="number">{formatMoney(order.total, order.currency)}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
      <OlderButton list={orders} />
    </>
  )
}

function OwedSales() {
  const { data, error } = useLoad<OwedSale[]>('/orders/owed')
  if (!data || data.length === 0) return <ErrorBox error={error} />
  return (
    <section className="card wide">
      <h2>{t('Counter sales with money to pay back')}</h2>
      <ul>
        {data.map((sale) => (
          <li key={sale.id}>
            <a href={`#/orders/${sale.id}`}>{sale.number}</a>, {formatMoney(sale.owed, sale.currency)}: {sale.isRefundWaiting ? t('Approve the refund') : t('Pay money back')}
          </li>
        ))}
      </ul>
    </section>
  )
}

export function OnlineOrdersPage() {
  const user = useUser()
  const [isOpen, setIsOpen] = useState(true)
  return (
    <>
      <h1>{t('Online orders')}</h1>
      {can(user, 'ManageOnlineOrders') && (
        <p>
          <a href="#/new-order">{t('Write down an order')}</a>
        </p>
      )}
      <div className="tabs" role="group" aria-label={t('Which orders')}>
        <button type="button" className="secondary" aria-pressed={isOpen} onClick={() => setIsOpen(true)}>
          {t('To do')}
        </button>
        <button type="button" className="secondary" aria-pressed={!isOpen} onClick={() => setIsOpen(false)}>
          {t('All')}
        </button>
      </div>
      {isOpen && can(user, 'ConfirmPayments', 'ApproveRefunds') && <OwedSales />}
      <OrderTable key={String(isOpen)} isOpen={isOpen} />
    </>
  )
}
