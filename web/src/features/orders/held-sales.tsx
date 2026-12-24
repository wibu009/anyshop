import { useEffect, useState } from 'react'
import type { Cart, SellItem } from './cart'
import { formatClock } from '../../shared/lib/format'
import { local, readStored, store } from '../../shared/lib/storage'
import { t } from '../../shared/i18n/t'

interface HeldSale {
  id: string
  at: string
  cart: Cart
}

const most = 20
const changed = 'anyshop.held'

interface Props {
  locationId: string
  cart: Cart
  onChange: (update: (cart: Cart) => Cart) => void
  find: (variantId: string) => Pick<SellItem, 'name'> | undefined
}

/**
 * Sales that wait while the next customer pays. They stay in this browser, also over a reload and without a connection.
 * They hold no stock: what somebody else buys in the meantime is gone.
 */
export function HeldSales({ locationId, cart, onChange, find }: Props) {
  const key = `${changed}.${locationId}`
  const read = () => readStored<HeldSale[]>(local, key) ?? []
  const [held, setHeld] = useState(read)
  const [isFull, setIsFull] = useState(false)
  const empty: Cart = { lines: [], discount: '', discountReason: '' }

  // Another tab of the same till works with the same sales.
  useEffect(() => {
    const load = () => setHeld(readStored<HeldSale[]>(local, key) ?? [])
    load()
    window.addEventListener('storage', load)
    return () => window.removeEventListener('storage', load)
  }, [key])

  /** The cart is only emptied after the browser has really kept it. */
  const save = (next: HeldSale[]) => {
    store(local, key, next.length > 0 ? next : undefined)
    const saved = read()
    setHeld(saved)
    const isSaved = saved.length === next.length
    setIsFull(!isSaved)
    return isSaved
  }
  const now = (): HeldSale => ({ id: crypto.randomUUID(), at: new Date().toISOString(), cart })
  const hold = () => {
    if (save([...read(), now()])) onChange(() => empty)
  }
  const take = (id: string) => {
    const all = read()
    const sale = all.find((h) => h.id === id)
    const rest = all.filter((h) => h.id !== id)
    // Whatever is in the cart now waits instead.
    if (!sale) setHeld(all)
    else if (save(cart.lines.length > 0 ? [...rest, now()] : rest)) onChange(() => sale.cart)
  }
  const nameOf = (sale: HeldSale) => {
    const [first, ...others] = sale.cart.lines
    const name = find(first?.variantId ?? '')?.name ?? '…'
    return others.length === 0 ? name : t('{name} and {count} more', { name, count: others.length })
  }

  if (held.length === 0 && cart.lines.length === 0) return null
  return (
    <div className="held" role="group" aria-label={t('Sales on hold')}>
      {cart.lines.length > 0 && (
        <button type="button" className="secondary" disabled={held.length >= most} onClick={hold}>
          {t('Hold this sale')}
        </button>
      )}
      {held.map((sale) => (
        <span key={sale.id} className="held-sale">
          <button type="button" className="secondary" onClick={() => take(sale.id)}>
            {t('Go on with {name}', { name: nameOf(sale) })} <small>{formatClock(sale.at).slice(0, 5)}</small>
          </button>
          <button
            type="button"
            className="plain"
            aria-label={t('Throw away {name}', { name: nameOf(sale) })}
            onClick={() => confirm(t('Throw this sale away?')) && save(read().filter((h) => h.id !== sale.id))}
          >
            ×
          </button>
        </span>
      ))}
      {isFull && <p className="error">{t('This browser could not save it. Its storage may be full.')}</p>}
    </div>
  )
}
