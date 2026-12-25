import { formatQuantity } from '../../../shared/lib/units'
import { can, useUser } from '../../account/user-context'
import { useCatalog } from '../../catalog/use-catalog'
import { locationName } from '../location-select'
import type { Location, Movement } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatDate, formatMoney, formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const reasons: Record<string, string> = { WriteOff: t('Damaged or lost'), SupplierReturn: t('Sent back to the supplier') }

export function LedgerPage() {
  const user = useUser()
  const movements = usePages<Movement>('/stock-movements', (m) => m.id)
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')

  return (
    <>
      <h1>{t('Stock ledger')}</h1>
      <p className="muted">{t('Every change of stock, newest first. Entries are never edited or deleted.')}</p>
      <ErrorBox error={movements.error ?? catalog.error ?? locations.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Time')}</th>
              <th>{t('Product')}</th>
              <th>{t('Location')}</th>
              <th>{t('Reason')}</th>
              <th className="number">{t('Quantity')}</th>
              <th className="number">{t('Cost per piece')}</th>
              <th>{t('By')}</th>
            </tr>
          </thead>
          <tbody>
            {movements.items?.map((m) => (
              <tr key={m.id}>
                <td>{formatTime(m.createdAt)}</td>
                <td>
                  {catalog.find(m.variantId)?.name}
                  {m.batch && <div className="muted">{[m.batch.code, m.batch.expiresOn && t('expires on {day}', { day: formatDate(m.batch.expiresOn) })].filter(Boolean).join(', ')}</div>}
                </td>
                <td>{locationName(locations.data, m.locationId)}</td>
                <td>
                  {(m.reason === 'Sale' && can(user, 'Sell', 'TakeReturns', 'ViewOrders')) ||
                  (m.reason === 'Count' && can(user, 'AdjustStock')) ? (
                    <a href={`#/${m.reason === 'Sale' ? 'orders' : 'count'}/${m.sourceId}`}>{say(m.reason)}</a>
                  ) : (
                    (reasons[m.reason] ?? say(m.reason))
                  )}
                </td>
                <td className="number">
                  {m.quantity.startsWith('-') ? '' : '+'}
                  {formatQuantity(m.quantity)}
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
