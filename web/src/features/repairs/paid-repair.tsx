import type { Repair } from './types'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, shopCurrency } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

/** Reminds the cashier that this sale pays for a repair, and closes it. */
export function PaidRepair({ id }: { id: string }) {
  const { data, error } = useLoad<Repair>(`/repairs/${id}`)
  if (!data) return <ErrorBox error={error} />
  const { number, item, estimate } = data.summary
  if (data.closedAt) return <p className="warning">{t('The customer has {item} back already. Sell something else on the page "Sell".', { item })}</p>
  return (
    <p className="notice">
      {t('This sale pays for repair {number}: {item}. Add the parts and the work that the customer pays for.', { number: <a href={`#/repairs/${id}`}>{number}</a>, item })}
      {estimate && ' ' + t('The customer expects {amount}.', { amount: formatMoney(estimate, shopCurrency()) })}
    </p>
  )
}
