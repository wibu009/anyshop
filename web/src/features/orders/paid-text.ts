import type { Payment } from './types'
import { formatMoney } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What the customer paid, such as "50,000 VND in cash, 30,000 VND by bank transfer". */
export const paidText = (payments: Pick<Payment, 'method' | 'amount'>[], currency: string) =>
  payments.length === 0
    ? t('nothing to pay')
    : payments
        .map(({ method, amount }) => (method === 'BankTransfer' ? t('{amount} by bank transfer', { amount: formatMoney(amount, currency) }) : t('{amount} in cash', { amount: formatMoney(amount, currency) })))
        .join(', ')
