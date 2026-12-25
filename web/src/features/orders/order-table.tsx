import { sourceNames } from '../online/sources'
import type { OrderSummary } from './types'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ActorName } from '../../shared/ui/actor-name'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

export function OrderTable({ orders }: { orders: OrderSummary[] }) {
  return (
    <div className="table orders">
      <table>
        <thead>
          <tr>
            <th>{t('Number')}</th>
            <th>{t('Time')}</th>
            <th>{t('From')}</th>
            <th>{t('State')}</th>
            <th>{t('Payment')}</th>
            <th className="number">{t('Total')}</th>
            <th>{t('Sold by')}</th>
          </tr>
        </thead>
        <tbody>
          {orders.map((order) => (
            <tr key={order.id}>
              <td>
                <a href={`#/orders/${order.id}`}>{order.number}</a>
              </td>
              <td>{formatTime(order.createdAt)}</td>
              <td>{order.source ? sourceNames[order.source] : t('Counter')}</td>
              <td>
                <span className="state" data-tone={order.status === 'Completed' ? 'good' : order.status === 'Cancelled' ? undefined : 'wait'}>
                  {say(order.status)}
                </span>
              </td>
              <td>
                <span className="state" data-tone={{ Paid: 'good', Unpaid: 'wait', PartiallyPaid: 'wait' }[order.paymentStatus]}>
                  {say(order.paymentStatus).replace(/(?<=[a-z])(?=[A-Z])/g, ' ')}
                </span>
              </td>
              <td className="number">{formatMoney(order.total, order.currency)}</td>
              <td>
                <ActorName actor={order.actor} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
