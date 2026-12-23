import type { OnlineOrderSummary } from './types'

type Tone = 'wait' | 'good' | 'bad' | undefined

/** What someone in the shop has to do next, in a few words. */
export function nextStep(order: OnlineOrderSummary): [text: string, tone: Tone] {
  if (order.isRefundWaiting) return ['Approve a refund', 'bad']
  if (order.shipment === 'Failed') return ['Delivery failed', 'bad']
  // An order that is still going on can owe money as well, but then sending it comes first.
  if (order.owed !== '0' && order.status !== 'Confirmed') return ['Pay money back', 'bad']
  if (order.status === 'Cancelled') return ['Cancelled', undefined]
  if (order.status === 'Completed') return ['Done', 'good']
  if (order.isOnTheWay) return ['On the way', undefined]
  if (order.payment === 'BankTransfer' && order.payBefore) return ['Wait for the money', 'wait']
  if (order.payment === 'BankTransfer' && order.paymentStatus === 'PartiallyPaid') return ['Partly paid', 'wait']
  return [order.delivery === 'Pickup' ? 'Pack for pick up' : 'Pack and send', 'wait']
}
