import type { Payment } from './types'
import { formatMoney } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What the customer paid, such as "50,000 VND in cash, 30,000 VND by bank transfer". */
export function paidText(payments: Pick<Payment, 'method' | 'amount'>[], currency: string, due = '0') {
  const parts = payments.map(({ method, amount }) => (method === 'GiftCard' ? t('{amount} with a gift card', { amount: formatMoney(amount, currency) }) : method === 'BankTransfer' ? t('{amount} by bank transfer', { amount: formatMoney(amount, currency) }) : t('{amount} in cash', { amount: formatMoney(amount, currency) })))
  if (due !== '0') parts.push(t('{amount} later', { amount: formatMoney(due, currency) }))
  return parts.length === 0 ? t('nothing to pay') : parts.join(', ')
}
