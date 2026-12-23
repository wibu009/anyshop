import type { Location, Movement, Product } from '../api'
import { useLoad, usePages } from '../hooks'
import { ActorName, ErrorBox, formatMoney, formatNumber, formatTime, OlderButton } from '../ui'

export function LedgerPage() {
  const movements = usePages<Movement>('/stock-movements')
  const products = useLoad<Product[]>('/products')
  const locations = useLoad<Location[]>('/locations')

  const productName = (variantId: string) =>
    products.data?.find((p) => p.variants.some((v) => v.id === variantId))?.name

  return (
    <>
      <h1>Stock ledger</h1>
      <p className="muted">Every change of stock, newest first. Entries are never edited or deleted.</p>
      <ErrorBox error={movements.error ?? products.error ?? locations.error} />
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
                <td>{productName(m.variantId)}</td>
                <td>{locations.data?.find((l) => l.id === m.locationId)?.name}</td>
                <td>{m.reason === 'Sale' ? <a href={`#/orders/${m.sourceId}`}>Sale</a> : m.reason}</td>
                <td className="number">
                  {m.quantity.startsWith('-') ? '' : '+'}
                  {formatNumber(m.quantity)}
                </td>
                <td className="number">{formatMoney(m.unitCost)}</td>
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
