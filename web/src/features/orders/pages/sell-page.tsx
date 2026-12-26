import { useEffect, useMemo, useState } from 'react'
import { addToCart, emptyCart, readCart, type Cart } from '../cart'
import { CartPicker } from '../cart-editor'
import { ProductTiles } from '../product-tiles'
import { isAllowed, useConfirmations, type ConfirmedRule } from '../sale-rules'
import { HeldSales } from '../held-sales'
import { paidText } from '../paid-text'
import { SaleSlip } from '../sale-slip'
import { WaitingGuests } from '../waiting-guests'
import { readTab, TabBar, TabLines, useTabs, type Paying } from '../tabs'
import { keepEnter } from '../scanner'
import type { Order, Quote, SaleLine } from '../types'
import { BuyerPicker, payNow } from '../../customers/buyer-picker'
import type { Buyer } from '../../customers/types'
import { useCatalog, type CatalogItem } from '../../catalog/use-catalog'
import { LocationSelect } from '../../inventory/location-select'
import { PaidRepair } from '../../repairs/paid-repair'
import type { Location, StockLevel } from '../../inventory/types'
import { hasCardCode, useCounterPayment, type PaymentPart } from '../../payments/counter-payment'
import { ShiftSelect, useShift } from '../../payments/shift-select'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import type { Discount } from '../../../shared/lib/discount'
import { formatMoney } from '../../../shared/lib/format'
import { addSigned } from '../../../shared/lib/amounts'
import { CodeField } from '../../../shared/ui/code-field'
import { ErrorBox } from '../../../shared/ui/error-box'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'
import { useUnsavedWarning } from '../../../shared/hooks/use-unsaved-warning'

interface SellBody extends PaymentPart {
  locationId: string
  lines: SaleLine[]
  discount?: Discount
  discountReason?: string
  expectedTotal: string
  cashShiftId?: string
  confirmedRules?: ConfirmedRule[]
  customerId?: string
  paidLater?: string
  code?: string
  tabId?: string
  points?: number
  repairId?: string
}

interface RoundBody {
  tabId: string
  locationId: string
  name: string
  lines: SaleLine[]
  confirmedRules?: ConfirmedRule[]
}

/** What the products cost at this location. The server decides again when it calculates the sale. */
function useShelf(items: CatalogItem[], locationId: string) {
  const [prices, setPrices] = useState<Map<string, string>>()
  useEffect(() => {
    let current = true
    setPrices(undefined)
    if (locationId) {
      // Without an answer, the tiles show the normal prices.
      api.get<{ variantId: string; price: string }[]>(`/shelf-prices?locationId=${locationId}`).then((all) => current && setPrices(new Map(all.map((p) => [p.variantId, p.price]))), () => undefined)
    }
    return () => {
      current = false
    }
  }, [locationId])
  return prices?.size ? items.map((item) => (prices.has(item.id) ? { ...item, price: prices.get(item.id)!, salePrice: null } : item)) : items
}

function SoldNotice({ order }: { order: Order }) {
  const change = order.payments.find((p) => p.change && p.change !== '0')?.change
  return (
    <div className="success" role="status">
      {t('Sold. Order {link}, {paid}.{change}', { link: <a href={`#/orders/${order.id}`}>{order.number}</a>, paid: paidText(order.payments, order.currency, order.due), change: change && <strong>{' '}{t('Give {change} back.', { change: formatMoney(change, order.currency) })}</strong> })}{' '}
      <a href={`#/receipt/${order.id}`}>{t('Print the receipt')}</a>
    </div>
  )
}

/** @param repairId Something that is ready. The customer pays for it now. */
export function SellPage({ repairId }: { repairId?: string }) {
  const catalog = useCatalog()
  const [isRepairPaid, setIsRepairPaid] = useState(false)
  // Until it is paid, everything on this page is about the repair, so nobody serves another customer in between.
  const openRepair = isRepairPaid ? undefined : repairId
  const locations = useLoad<Location[]>('/locations')
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const sale = useSafeSubmit<SellBody, Order>('sale', '/counter-sales', { isPersonal: hasCardCode })
  const [locationId, setLocationId] = useState('')
  const shift = useShift(locationId, sale.error)
  const shelf = useShelf(catalog.forSale, locationId)
  const [cart, setCart] = useState<Cart>(emptyCart)
  const [isScanning, setIsScanning] = useState(false)
  const [quote, setQuote] = useState<Quote>()
  const [buyer, setBuyer] = useState<Buyer>()
  const [code, setCode] = useState('')
  const due = payNow(quote?.total, buyer)
  const payment = useCounterPayment(due, true)
  const { clearCards } = payment
  const [confirmed, setConfirmed] = useConfirmations(quote?.rules, cart.lines.length === 0)
  // An empty cart is the next customer.
  useEffect(() => {
    if (cart.lines.length > 0) return
    setBuyer(undefined)
    setCode('')
    // Their gift card must not pay for somebody else.
    clearCards()
  }, [cart.lines.length, clearCards])
  useUnsavedWarning(cart.lines.length > 0)
  const [quoteError, setQuoteError] = useState<unknown>()
  const [sold, setSold] = useState<Order>()
  const tabs = useTabs(locationId)
  const round = useSafeSubmit<RoundBody, void>('round', '/tabs/rounds')
  const [table, setTable] = useState<string>()
  const [paying, setPaying] = useState<Paying>()
  const tab = table === undefined ? undefined : tabs.find(table)
  // Either the table orders something, or it pays what it ordered before.
  const isAdding = table !== undefined && cart.lines.length > 0
  const ordered = JSON.stringify(tab && !isAdding ? readTab(tab, paying) : [])
  const content = useMemo(() => {
    const lines = JSON.parse(ordered) as SaleLine[]
    const read = readCart(cart, lines)
    return read && { ...read, ...(lines.length > 0 && { tabId: tab?.id }) }
  }, [cart, ordered, tab?.id])

  // What a table orders is paid later, and then the guests decide.
  const usedPoints = isAdding ? 0 : (buyer?.points ?? 0)
  // The server calculates the total. A refused sale asks again, because a price may have changed.
  useEffect(() => {
    let current = true
    setQuote(undefined)
    setQuoteError(undefined)
    if (content && locationId) {
      api.post<Quote>('/counter-sales/quote', { locationId, ...content, ...(buyer && { customerId: buyer.id }), ...(code && { code }), ...(usedPoints > 0 && { points: usedPoints }) }).then(
        (q) => current && setQuote(q),
        (e: unknown) => current && setQuoteError(e),
      )
    }
    return () => {
      current = false
    }
  }, [content, locationId, sale.error, code, buyer?.id, usedPoints])

  const changeCart = (update: (cart: Cart) => Cart) => {
    setSold(undefined)
    setCart(update)
  }

  /** Whoever comes next pays in another way. What is in the cart goes with its buyer. */
  const forget = () => {
    setPaying(undefined)
    if (cart.lines.length > 0) return
    setBuyer(undefined)
    setCode('')
    payment.reset()
  }

  const choose = (next?: string) => {
    if (next === table) return
    setSold(undefined)
    forget()
    setTable(next)
    // What was given for the last table is not for this one.
    setCart((now) => ({ ...now, lines: now.lines.map((l) => ({ ...l, discount: '' })), discount: '', discountReason: '' }))
    setConfirmed([])
    void tabs.reload()
  }

  const written = () => {
    setCart(emptyCart)
    void tabs.reload()
  }

  const done = (order: Order, sent?: SellBody) => {
    // It is with the customer now, so the next sale is a normal one again.
    if (sent?.repairId) setIsRepairPaid(true)
    setSold(order)
    setCart(emptyCart)
    setConfirmed([])
    setBuyer(undefined)
    payment.reset()
    setCode('')
    setPaying(undefined)
    void levels.reload()
    void tabs.reload()
  }

  return (
    <>
      <h1>{t('Sell at the counter')}</h1>
      <ErrorBox error={catalog.error ?? locations.error ?? levels.error} />
      {repairId && <PaidRepair key={String(isRepairPaid)} id={repairId} />}
      {sale.unanswered && <UnansweredNotice what={t('sale')} onRetry={() => void sale.retry(done)} onDiscard={sale.discard} />}
      {round.unanswered && <UnansweredNotice what={t('order of a table')} onRetry={() => void round.retry(written)} onDiscard={round.discard} />}
      <form
        onKeyDown={keepEnter}
        onSubmit={(e) => {
          e.preventDefault()
          if (isAdding || !quote || !content || !payment.isReady) return
          setSold(undefined)
          void sale.submit(
            {
              locationId,
              ...content,
              ...(cart.discountReason && { discountReason: cart.discountReason }),
              expectedTotal: quote.total,
              ...(shift.id && { cashShiftId: shift.id }),
              ...payment.body,
              ...(confirmed.length > 0 && { confirmedRules: confirmed }),
              ...(code && { code }),
              ...(openRepair && { repairId: openRepair }),
              ...(buyer && { customerId: buyer.id, ...(usedPoints > 0 && { points: usedPoints }), ...(buyer.later.trim() && { paidLater: buyer.later.trim() }) }),
            },
            done,
          )
        }}
      >
        <fieldset className="counter" disabled={sale.busy || sale.unanswered || round.busy || round.unanswered} style={{ border: 0, padding: 0, margin: 0 }}>
          <div className="shelf">
            <div className="shelf-top">
              <LocationSelect locations={locations.data} value={locationId} onChange={(id) => {
                setLocationId(id)
                setTable(undefined)
                forget()
              }} />
              {locationId && <ShiftSelect shift={shift} />}
            </div>
            {locationId && (
              <>
                {!openRepair && <WaitingGuests key={locationId} locationId={locationId} onAccepted={() => void tabs.reload()} />}
                {tabs.isUsed && !openRepair && <TabBar tabs={tabs} table={table} onChoose={choose} />}
                {table === undefined && !openRepair && <HeldSales locationId={locationId} cart={cart} onChange={changeCart} find={catalog.find} payment={payment} buyer={buyer} onBuyer={setBuyer} code={code} onCode={setCode} onSwap={() => setConfirmed([])} isScanning={isScanning} />}
                <CartPicker cart={cart} onChange={changeCart} onScanning={setIsScanning} catalog={catalog} levels={levels.data} locationId={locationId} />
                <ProductTiles items={shelf} cart={cart} onChoose={(item) => changeCart((now) => addToCart(now, item))} />
              </>
            )}
          </div>
          <SaleSlip
            cart={cart}
            onChange={changeCart}
            catalog={catalog}
            locationId={locationId}
            quote={quote}
            confirmed={confirmed}
            onConfirm={setConfirmed}
            error={quoteError ?? (isAdding ? round.error : sale.error)}
            payment={payment}
            refusal={sale.error}
            code={<CodeField code={code} onChange={setCode} problem={quote?.codeProblem} name={quote?.rules.find((r) => r.code)?.name} />}
            buyer={<BuyerPicker buyer={buyer} onChange={setBuyer} total={quote?.total} payable={quote && addSigned([quote.subtotal, `-${quote.discount}`, quote.pointsDiscount ?? '0'])} currency={quote?.currency} refusal={sale.error} />}
            isPaidLater={due === '0' && quote?.total !== '0'}
            isReady={Boolean(quote && locationId && !quote.codeProblem) && !isScanning}
            done={sold && <SoldNotice order={sold} />}
            tab={tab ? <TabLines key={tab.id} tab={tab} paying={paying} onPaying={setPaying} isAdding={isAdding} onChanged={() => void tabs.reload()} onMoved={(name) => void tabs.reload().then(() => setTable(name))} /> : table !== undefined && !sold && cart.lines.length === 0 ? <p className="muted">{t('Tap what {table} orders.', { table })}</p> : undefined}
            earns={isAdding ? undefined : quote?.earnsPoints}
            payingTable={tab && !isAdding ? tab.name : undefined}
            writeDown={isAdding ? (
              <button
                type="button"
                className="pay"
                disabled={!quote || isScanning || !isAllowed(quote.rules, confirmed)}
                onClick={() => content && void round.submit({ tabId: tab?.id ?? crypto.randomUUID(), locationId, name: table!, lines: content.lines, ...(confirmed.length > 0 && { confirmedRules: confirmed }) }, written)}
              >
                {t('Write down for {table}', { table: table! })}
              </button>
            ) : undefined}
          />
        </fieldset>
      </form>
    </>
  )
}
