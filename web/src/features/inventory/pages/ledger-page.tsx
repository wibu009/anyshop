import { can, useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import type { Location, Movement } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatMoney, formatNumber, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'

const reasons: Record<string, string> = { WriteOff: 'Damaged or lost' }

export function LedgerPage() {
  const user = useUser()
  const movements = usePages<Movement>('/stock-movements', (m) => m.id)
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')

  return (
    <>
      <h1>Stock ledger</h1>
      <p className="muted">Every change of stock, newest first. Entries are never edited or deleted.</p>
      <ErrorBox error={movements.error ?? catalog.error ?? locations.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Time</th>
              <th>Product</th>
              <th>Location</th>
              <th>Reason</th>
              <th className="number">Quantity</th>
              <th className="number">Cost per piece</th>
              <th>By</th>
            </tr>
          </thead>
          <tbody>
            {movements.items?.map((m) => (
              <tr key={m.id}>
                <td>{formatTime(m.createdAt)}</td>
                <td>{catalog.find(m.variantId)?.name}</td>
                <td>{locations.data?.find((l) => l.id === m.locationId)?.name}</td>
                <td>
                  {(m.reason === 'Sale' && can(user, 'Sell', 'TakeReturns', 'ViewOrders')) ||
                  (m.reason === 'Count' && can(user, 'AdjustStock')) ? (
                    <a href={`#/${m.reason === 'Sale' ? 'orders' : 'count'}/${m.sourceId}`}>{m.reason}</a>
                  ) : (
                    (reasons[m.reason] ?? m.reason)
                  )}
                </td>
                <td className="number">
                  {m.quantity.startsWith('-') ? '' : '+'}
                  {formatNumber(m.quantity)}
                </td>
                <td className="number">{m.unitCost ? formatMoney(m.unitCost) : '—'}</td>
                <td>
                  <ActorName actor={m.actor} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={movements} />
    </>
  )
}
