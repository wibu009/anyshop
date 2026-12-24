import type { OnlineOrderSummary } from './types'
import { t } from '../../shared/i18n/t'

type Tone = 'wait' | 'good' | 'bad' | undefined

/** Whether somebody has to pack the order now. */
export const isToPack = (order: OnlineOrderSummary) =>
  order.status === 'Confirmed' && !order.isMoneyHeld && !order.missesGoods && !order.isRefundWaiting && order.shipment !== 'Failed' && !order.isOnTheWay && !(order.payment !== 'OnReceipt' && (order.payBefore || order.paymentStatus === 'PartiallyPaid'))

/** What someone in the shop has to do next, in a few words. */
export function nextStep(order: OnlineOrderSummary): [text: string, tone: Tone] {
  if (order.isMoneyHeld) return [t('Money held by the gateway'), 'bad']
  if (order.missesGoods) return [t('Goods are missing'), 'bad']
  if (order.isRefundWaiting) return [t('Approve a refund'), 'bad']
  if (order.shipment === 'Failed') return [t('Delivery failed'), 'bad']
  // An order that is still going on can owe money as well, but then sending it comes first.
  if (order.owed !== '0' && order.status !== 'Confirmed') return order.onItsWayBack === order.owed ? [t('Refund on its way'), undefined] : [t('Pay money back'), 'bad']
  if (order.status === 'Cancelled') return [t('Cancelled'), undefined]
  if (order.status === 'Completed') return [t('Done'), 'good']
  if (order.isLate) return [t('Late'), 'bad']
  if (order.isOnTheWay) return [t('On the way'), undefined]
  if (order.payment !== 'OnReceipt' && order.payBefore) return [t('Wait for the money'), 'wait']
  if (order.payment !== 'OnReceipt' && order.paymentStatus === 'PartiallyPaid') return [t('Partly paid'), 'wait']
  return [order.delivery === 'Pickup' ? t('Pack for pick up') : t('Pack and send'), 'wait']
}
