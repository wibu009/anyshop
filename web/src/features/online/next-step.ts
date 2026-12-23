import type { OnlineOrderSummary } from './types'

type Tone = 'wait' | 'good' | 'bad' | undefined

/** What someone in the shop has to do next, in a few words. */
export function nextStep(order: OnlineOrderSummary): [text: string, tone: Tone] {
  if (order.isRefundWaiting) return ['Approve a refund', 'bad']
  if (order.status === 'Cancelled') return ['Cancelled', undefined]
  if (order.status === 'Completed') return ['Done', 'good']
  if (order.isOnTheWay) return ['On the way', undefined]
  if (order.payment === 'BankTransfer' && order.paymentStatus !== 'Paid') return [order.paymentStatus === 'PartiallyPaid' ? 'Partly paid' : 'Wait for the money', 'wait']
  return [order.delivery === 'Pickup' ? 'Pack for pick up' : 'Pack and send', 'wait']
}
