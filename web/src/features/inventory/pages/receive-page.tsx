import { useState } from 'react'
import type { Product } from '../../catalog/types'
import type { Location } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'

interface ReceiveBody {
  locationId: string
  lines: { variantId: string; quantity: string; unitCost: string }[]
}

export function ReceivePage() {
  const products = useLoad<Product[]>('/products')
  const locations = useLoad<Location[]>('/locations')
  const receipt = useSafeSubmit<ReceiveBody, unknown>('goods receipt', '/goods-receipts')
  const [locationId, setLocationId] = useState('')
  const [variantId, setVariantId] = useState('')
  const [quantity, setQuantity] = useState('')
  const [unitCost, setUnitCost] = useState('')
  const [saved, setSaved] = useState(false)

  const done = () => {
    setSaved(true)
    setQuantity('')
    setUnitCost('')
  }

  return (
    <>
      <h1>Receive goods</h1>
      <ErrorBox error={products.error ?? locations.error} />
      {receipt.unanswered && (
        <UnansweredNotice what="goods receipt" onRetry={() => void receipt.retry(done)} onDiscard={receipt.discard} />
      )}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          setSaved(false)
          void receipt.submit({ locationId, lines: [{ variantId, quantity, unitCost }] }, done)
        }}
      >
        <Field label="Location" error={fieldError(receipt.error, 'locationId')}>
          <select value={locationId} onChange={(e) => setLocationId(e.target.value)} required>
            <option value="">Choose…</option>
            {locations.data?.map((l) => (
              <option key={l.id} value={l.id}>
                {l.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Product">
          <select value={variantId} onChange={(e) => setVariantId(e.target.value)} required>
            <option value="">Choose…</option>
            {products.data?.flatMap((p) =>
              p.variants.map((v) => (
                <option key={v.id} value={v.id}>
                  {p.name} ({v.sku})
                </option>
              )),
            )}
          </select>
        </Field>
        <Field label="Quantity" error={fieldError(receipt.error, 'lines.0.quantity')}>
          <input value={quantity} onChange={(e) => setQuantity(e.target.value)} required inputMode="numeric" />
        </Field>
        <Field label="Cost per piece" error={fieldError(receipt.error, 'lines.0.unitCost')}>
          <input value={unitCost} onChange={(e) => setUnitCost(e.target.value)} required inputMode="decimal" />
        </Field>
        <button disabled={receipt.busy || receipt.unanswered}>Receive</button>
        <ErrorBox error={receipt.error} />
      </form>
      {saved && (
        <div className="success" role="status">
          Goods received. <a href="#/stock">See stock</a>
        </div>
      )}
    </>
  )
}
