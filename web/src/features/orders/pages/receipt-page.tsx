import { Receipt } from '../receipt'
import type { Order } from '../types'
import type { Location } from '../../inventory/types'
import type { Setting } from '../../configuration/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

export function ReceiptPage({ id }: { id: string }) {
  const { data: order, error } = useLoad<Order>(`/orders/${id}`)
  const settings = useLoad<Setting[]>('/configuration/settings')
  const locations = useLoad<Location[]>('/locations')
  if (!order || (!locations.data && !locations.error) || !settings.data) return <ErrorBox error={error ?? settings.error} />

  const text = (key: string) => String(settings.data?.find((s) => s.key === key)?.value ?? '')
  return (
    <>
      <p className="no-print">
        <button type="button" onClick={() => window.print()}>
          {t('Print')}
        </button>{' '}
        <a href={`#/orders/${order.id}`}>{t('Back to the order')}</a>
      </p>
      <Receipt order={order} texts={{ paper: text('receipt-paper'), header: [text('receipt-header'), locations.data?.find((l) => l.id === order.locationId)?.address].filter(Boolean).join('\n'), footer: text('receipt-footer') }} />
    </>
  )
}
