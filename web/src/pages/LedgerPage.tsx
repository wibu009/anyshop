import type { Location, Movement, Product } from '../api'
import { useLoad } from '../hooks'
import { ErrorBox, formatNumber, formatTime } from '../ui'

export function LedgerPage() {
  const movements = useLoad<Movement[]>('/stock-movements')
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
            </tr>
          </thead>
          <tbody>
            {movements.data?.map((m) => (
              <tr key={m.id}>
                <td>{formatTime(m.createdAt)}</td>
                <td>{productName(m.variantId)}</td>
                <td>{locations.data?.find((l) => l.id === m.locationId)?.name}</td>
                <td>{m.reason}</td>
                <td className="number">
                  {m.quantity.startsWith('-') ? '' : '+'}
                  {formatNumber(m.quantity)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
