import { useEffect, useState } from 'react'
import type { Cart, SellItem } from './cart'
import type { Buyer, CustomerMatch } from '../customers/types'
import type { CounterPaymentState, PaymentDraft } from '../payments/counter-payment'
import { api } from '../../shared/api/client'
import { formatClock } from '../../shared/lib/format'
import { local, readStored, store } from '../../shared/lib/storage'
import { t } from '../../shared/i18n/t'

interface HeldSale {
  id: string
  at: string
  cart: Cart
  payment: PaymentDraft
  /** Without a name. It would stay in this browser after somebody asked to be forgotten. */
  buyer?: Omit<Buyer, 'name'>
  code?: string
}

const most = 20
const changed = 'anyshop.held'

interface Props {
  locationId: string
  cart: Cart
  onChange: (update: (cart: Cart) => Cart) => void
  find: (variantId: string) => Pick<SellItem, 'name'> | undefined
  payment: CounterPaymentState
  /** Without a connection, nobody knows the customers. */
  buyer?: Buyer
  onBuyer?: (buyer?: Buyer) => void
  /** Without a connection, nobody can count codes. */
  code?: string
  onCode?: (code: string) => void
  /** Another customer is at the counter now, so whatever was confirmed for the last one does not count. */
  onSwap: () => void
  /** A scan is still on its way, and it belongs to the sale on the screen. */
  isScanning: boolean
}

/** The names of the customers whose sales wait. Nothing for somebody who was removed. */
function useNames(ids: string[]) {
  const [names, setNames] = useState<Record<string, string>>({})
  const wanted = [...new Set(ids)].join(' ')
  useEffect(() => {
    let current = true
    for (const id of wanted.split(' ').filter(Boolean))
      api.get<CustomerMatch>(`/customers/${id}/match`).then(
        ({ name }) => current && setNames((all) => ({ ...all, [id]: name })),
        // The sale then has the name of its goods.
        () => {},
      )
    return () => {
      current = false
    }
  }, [wanted])
  return names
}

/**
 * Sales that wait while the next customer pays. They stay in this browser, also over a reload and without a connection.
 * They hold no stock: what somebody else buys in the meantime is gone.
 */
export function HeldSales({ locationId, cart, onChange, find, payment, buyer, onBuyer, code, onCode, onSwap, isScanning }: Props) {
  const key = `${changed}.${locationId}`
  const read = () => readStored<HeldSale[]>(local, key) ?? []
  const [held, setHeld] = useState(read)
  const [problem, setProblem] = useState('')
  const names = useNames(onBuyer ? held.flatMap((h) => h.buyer?.id ?? []) : [])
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
    const isSaved = JSON.stringify(saved) === JSON.stringify(next)
    setProblem(isSaved ? '' : t('This browser could not save it. Its storage may be full.'))
    return isSaved
  }
  const now = (): HeldSale => ({ id: crypto.randomUUID(), at: new Date().toISOString(), cart, payment: payment.draft, ...(buyer && { buyer: { id: buyer.id, later: buyer.later } }), ...(code && { code }) })
  const show = (sale?: HeldSale) => {
    onChange(() => sale?.cart ?? empty)
    payment.reset(sale?.payment)
    onBuyer?.(sale?.buyer)
    onCode?.(sale?.code ?? '')
    onSwap()
  }
  const hold = () => {
    if (save([...read(), now()])) show()
  }
  const take = (id: string) => {
    const all = read()
    const sale = all.find((h) => h.id === id)
    const rest = all.filter((h) => h.id !== id)
    // Whatever is in the cart now waits instead.
    if (!sale) setHeld(all)
    else if (sale.buyer && !onBuyer) setProblem(t('This sale belongs to a customer. Go on with it when there is a connection.'))
    else if (sale.code && !onCode) setProblem(t('This sale has a code. Go on with it when there is a connection.'))
    else if (sale.cart.lines.some((l) => !find(l.variantId))) setProblem(t('A product of this sale is not in the list here. Go on with it when there is a connection.'))
    else if (save(cart.lines.length > 0 ? [...rest, now()] : rest)) show(sale)
  }
  const nameOf = (sale: HeldSale) => {
    const [first, ...others] = sale.cart.lines
    const name = names[sale.buyer?.id ?? ''] ?? find(first?.variantId ?? '')?.name ?? '…'
    return others.length === 0 ? name : t('{name} and {count} more', { name, count: others.length })
  }

  if (held.length === 0 && cart.lines.length === 0) return null
  return (
    <div className="held" role="group" aria-label={t('Sales on hold')}>
      {cart.lines.length > 0 && (
        <button type="button" className="secondary" disabled={held.length >= most || isScanning} onClick={hold}>
          {t('Hold this sale')}
        </button>
      )}
      {held.map((sale) => (
        <span key={sale.id} className="held-sale">
          <button type="button" className="secondary" disabled={isScanning} onClick={() => take(sale.id)}>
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
      {problem && <p className="error">{problem}</p>}
    </div>
  )
}
