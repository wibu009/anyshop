import { OrderTable } from '../order-table'
import type { OrderSummary } from '../types'
import { usePages } from '../../../shared/hooks/use-pages'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'

export function OrdersPage() {
  const orders = usePages<OrderSummary>('/orders', (o) => o.id)
  return (
    <>
      <h1>Orders</h1>
      <ErrorBox error={orders.error} />
      {orders.items?.length === 0 && <p>Nothing has been sold yet.</p>}
      {orders.items && orders.items.length > 0 && <OrderTable orders={orders.items} />}
      <OlderButton list={orders} />
    </>
  )
}
