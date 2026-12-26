import { isDivided, type Unit } from '../../shared/lib/units'
import { readScaleLabel } from '../orders/scale-label'
import { useMemo, useState } from 'react'
import { priceSale, PricingError, type Priced } from './pricing'
import { applyRules, momentOf } from './rules'
import type { Remembered, WaitingSale } from './till-store'
import { saveSale } from './till-store'
import type { OfflineLine } from './types'
import { canSellOffline, hasUnansweredSale, useTill } from './use-till'
import type { AppliedRule } from '../orders/types'
import { addToCart, emptyCart, readCart, type Cart, type SellItem } from '../orders/cart'
import { CartPicker } from '../orders/cart-editor'
import { ProductTiles } from '../orders/product-tiles'
import { useConfirmations } from '../orders/sale-rules'
import { HeldSales } from '../orders/held-sales'
import { paidText } from '../orders/paid-text'
import { SaleSlip } from '../orders/sale-slip'
import { useCounterPayment } from '../payments/counter-payment'
import { keepEnter } from '../orders/scanner'
import { Receipt } from '../orders/receipt'
import { useAction } from '../../shared/hooks/use-action'
import { subtract } from '../../shared/lib/amount'
import { describeExtras, isOutdated, missingExtras, priceWith } from '../../shared/lib/extras'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'
import { useUnsavedWarning } from '../../shared/hooks/use-unsaved-warning'

const clean = (code: string) => code.trim().toUpperCase()
const mostPieces = 1_000_000

/** What the server would refuse must not be sold here either: once the customer has left, nobody can correct it. */
function check(lines: OfflineLine[], unitOf: (variantId: string) => Unit | undefined) {
  if (lines.length > 200) throw new PricingError(t('A sale can have at most 200 products.'))
  const serials = new Set<string>()
  for (const line of lines) {
    if (line.serial === undefined) {
      const isRight = isDivided(unitOf(line.variantId)) ? /^\d+(\.\d{1,3})?$/ : /^\d+$/
      if (!isRight.test(line.quantity ?? '') || !(Number(line.quantity) > 0) || Number(line.quantity) > mostPieces)
        throw new PricingError(isDivided(unitOf(line.variantId)) ? t('A quantity has at most three decimals and is more than 0.') : t('A quantity must be a whole number, without dots or commas.'))
    } else {
      if (line.serial.length > 64) throw new PricingError(t('This is not a serial number.'))
      const piece = `${line.variantId} ${line.serial}`
      if (serials.has(piece)) throw new PricingError(t('The serial number {serial} is in the cart twice.', { serial: line.serial }))
      serials.add(piece)
    }
  }
  if (lines.some((l) => !isPercent(l.discount?.percent))) throw new PricingError(t('A discount can have at most 2 decimal places.'))
}

const isPercent = (percent: string | undefined) => percent === undefined || /^\d{1,3}(\.\d{1,2})?$/.test(percent)

/** Finds products and calculates like the server, with the price list that the browser saved (rule 8.5). */
function usePriceList({ list, shop }: Remembered, sales: WaitingSale[]) {
  return useMemo(() => {
    const items: SellItem[] = list.items.map((item) => ({
      id: item.id, name: [item.productName, item.options].filter(Boolean).join(', '), sku: item.sku, price: item.price, hasSerials: item.hasSerials,
      unit: item.unit ?? 'Piece', hasStock: item.hasStock ?? true, isBundle: item.isBundle ?? false, extras: item.extras ?? [],
      isArchived: item.isArchived, product: { name: item.productName, imageIds: [] },
    }))
    const byId = new Map(items.map((item) => [item.id, item]))
    const details = new Map(list.items.map((item) => [item.id, item]))
    const sold = new Set(sales.flatMap((s) => s.sale.lines.map((l) => `${l.variantId} ${l.serial}`)))
    const pieces = list.pieces.filter((p) => !sold.has(`${p.variantId} ${p.serial}`))
    const scan = (code: string) => {
      const byCode = (wanted: string) => list.items.find((i) => i.barcode === wanted.trim() && !i.isArchived) ?? list.items.find((i) => i.sku === clean(wanted))
      const item = byCode(code)
      if (item) return { variantId: item.id, serial: null }
      const label = readScaleLabel(code.trim(), list.scaleLabels)
      const weighed = label && byCode(label.product)
      if (weighed && weighed.unit !== 'Kilogram') throw new Error(t('This is the label of a scale, but “{name}” is not sold by the kilogram.', { name: weighed.productName }))
      if (weighed) return { variantId: weighed.id, serial: null, quantity: label.quantity }
      const found = pieces.filter((p) => p.serial === clean(code))
      if (found.length !== 1) throw new Error(t('The saved price list does not have this code.'))
      return { variantId: found[0]!.variantId, serial: found[0]!.serial }
    }
    const toLines = (cart: Cart): OfflineLine[] | undefined => {
      const lines = readCart(cart)?.lines.map((line): OfflineLine => {
        const item = details.get(line.variantId)
        if (!item) throw new PricingError(t('The saved price list does not have this product.'))
        if (isOutdated(item.extras ?? [], line.extras)) throw new PricingError(t('What a customer can choose for “{name}” has changed. Choose again.', { name: item.productName }))
        const missing = missingExtras(item.extras ?? [], line.extras)[0]
        if (missing) throw new PricingError(t('Choose “{group}” for “{name}”.', { group: missing.name, name: item.productName }))
        const serial = line.serial && clean(line.serial)
        if (serial && sold.has(`${line.variantId} ${serial}`)) throw new PricingError(t('The serial number {serial} was sold here already.', { serial }))
        const own = serial && list.pieces.find((p) => p.variantId === line.variantId && p.serial === serial)?.price
        return { ...line, ...(serial ? { serial } : { quantity: line.quantity?.trim() }), unitPrice: priceWith(own || item.price, item.extras ?? [], line.extras), taxRate: item.taxRate }
      })
      if (lines) check(lines, (id) => details.get(id)?.unit)
      if (!isPercent(readCart(cart)?.discount?.percent)) throw new PricingError(t('A discount can have at most 2 decimal places.'))
      return lines
    }
    /** Lists that were saved before the shop had rules have none. */
    const rule = (lines: OfflineLine[]) => {
      const { discounts, applied } = applyRules(list.rules ?? [], lines.map((l) => {
        const item = details.get(l.variantId)!
        return { kind: item.kind, product: item.productId, quantity: l.quantity ?? '1', unitPrice: l.unitPrice, isDivided: isDivided(item.unit) }
      }), momentOf(new Date(), list.dayStartHour ?? 0), shop.currencyDecimals)
      return { rules: applied, lines: lines.map((l, i): OfflineLine => (discounts[i] === '0' ? l : { ...l, ruleDiscount: discounts[i] })) }
    }
    const price = (lines: OfflineLine[], cart: Cart) =>
      priceSale(lines.map((l) => ({ ...l, quantity: l.quantity ?? '1' })), readCart(cart)?.discount, {
        currencyDecimals: shop.currencyDecimals, pricesIncludeTax: list.pricesIncludeTax, maxDiscountPercent: list.maxDiscountPercent,
      })
    return { items, find: (id: string) => byId.get(id), details, scan, piecesOf: (id: string) => pieces.filter((p) => p.variantId === id).map((p) => ({ serial: p.serial, note: null })), toLines, rule, price }
  }, [list, shop, sales])
}

function calculate(work: () => { lines: OfflineLine[]; priced: Priced; rules: AppliedRule[] } | undefined) {
  try {
    return { sale: work(), problem: undefined }
  } catch (e) {
    if (e instanceof PricingError) return { sale: undefined, problem: e }
    throw e
  }
}

/** Sells without a connection. The sale is saved in the browser and sent later. */
export function OfflineSell({ remembered, onLeave }: { remembered: Remembered; onLeave?: () => void }) {
  const { list, shop, user } = remembered
  const till = useTill()
  const prices = usePriceList(remembered, till.sales)
  const shifts = remembered.shifts.filter((s) => s.locationId === list.locationId)
  const [shiftId, setShiftId] = useState(shifts.length === 1 ? shifts[0]!.id : '')
  const [cart, setCart] = useState<Cart>(emptyCart)
  const [isScanning, setIsScanning] = useState(false)
  const [sold, setSold] = useState<WaitingSale>()
  const { busy, error, run } = useAction()
  const canSell = canSellOffline(till)

  const { sale, problem } = calculate(() => {
    const plain = prices.toLines(cart)
    if (!plain) return undefined
    const { lines, rules } = prices.rule(plain)
    return { lines, rules, priced: prices.price(lines, cart) }
  })
  const [confirmed, setConfirmed] = useConfirmations(sale?.rules, cart.lines.length === 0)
  useUnsavedWarning(cart.lines.length > 0)
  const hasDiscount = Boolean(cart.discount || cart.lines.some((l) => l.discount))
  const needsReason = hasDiscount && list.discountReasonRequired && !cart.discountReason.trim()
  const payment = useCounterPayment(sale?.priced.total)
  const quote = sale && {
    currency: shop.currency, subtotal: sale.priced.subtotal, discount: sale.priced.discount, tax: sale.priced.tax, total: sale.priced.total,
    lines: sale.lines.map((l, i) => ({
      variantId: l.variantId, serial: l.serial ?? null, quantity: l.quantity ?? '1', unitPrice: l.unitPrice, discount: sale.priced.lines[i]!.discount,
      lineTotal: sale.priced.lines[i]!.lineTotal,
    })),
    rules: sale.rules,
  }

  const changeCart = (update: (cart: Cart) => Cart) => {
    setSold(undefined)
    setCart(update)
  }

  const sell = () =>
    void run(async () => {
      if (!sale || !quote) return
      const [id, soldAt] = [crypto.randomUUID(), new Date()]
      const { cash, transferred, received, body } = payment
      if (cash === undefined) return
      const change = received ? subtract(received, cash, shop.currencyDecimals) : null
      const saved = await saveSale(list.prefix, (number) => ({
        sale: {
          id, tillId: till.till!.id, number, soldAt: soldAt.toISOString(), soldBy: user.id, pricesFrom: list.at, pricesIncludeTax: list.pricesIncludeTax,
          lines: sale.lines, total: quote.total,
          ...(sale.rules.length > 0 && { rules: sale.rules }),
          ...(cart.discount.trim() && { discount: readCart(cart)?.discount }),
          ...(hasDiscount && cart.discountReason.trim() && { discountReason: cart.discountReason.trim() }),
          ...body,
          ...(shiftId && { cashShiftId: shiftId }),
        },
        receipt: {
          number, currency: shop.currency, total: quote.total, createdAt: soldAt.toISOString(), discount: quote.discount, tax: quote.tax, exchangedFrom: null,
          returnableUntil: list.returnEnds.find((end) => soldAt < new Date(end.soldBefore))?.until ?? null,
          lines: quote.lines.map((l, i) => {
            const item = prices.details.get(l.variantId)!
            return { ...l, id: String(i), unit: item.unit, productName: item.productName, options: [item.options, describeExtras(item.extras ?? [], sale.lines[i]!.extras)].filter(Boolean).join(', '), note: sale.lines[i]!.note, orderDiscount: '0' }
          }),
          rules: quote.rules,
          payments: [
            ...(Number(cash) > 0 || !transferred ? [{ id, method: 'Cash', amount: cash, cashReceived: received || null, change }] : []),
            ...(transferred ? [{ id: `${id}-transfer`, method: 'BankTransfer', amount: transferred, cashReceived: null, change: null }] : []),
          ],
        },
      }))
      setSold(saved)
      setCart(emptyCart)
      setConfirmed([])
      payment.reset()
      await till.load()
      if (till.isConnected) await till.send()
    })

  const change = sold?.receipt.payments.find((p) => p.change)?.change
  return (
    <>
      <h1 className="no-print">{t('Sell without a connection')}</h1>
      {till.isConnected && (
        <p className="success no-print" role="status">
          {t('There is a connection. {link}', { link: <a href="#/sell" onClick={onLeave}>{t('Go on on the normal page')}</a> })}
        </p>
      )}
      {!canSell && (
        <p className="error no-print" role="alert">
          {t('The saved prices are too old, or the clock of this computer is wrong. Connect to the server before you go on selling.')}
        </p>
      )}
      {hasUnansweredSale(user.id) && (
        <p className="warning no-print" role="status">
          {t('The server did not confirm the last sale on the normal page. It may be saved. Do not enter it here again: open the page “Sell” once there is a connection, and send it again there.')}
        </p>
      )}
      <p className="muted no-print">
        {t('Prices from {at}, good until {goodUntil}. The till does not know what other tills and the web shop have sold since. Returns and exchanges need the connection.', { at: formatTime(list.at), goodUntil: formatTime(list.goodUntil) })}
      </p>
      {sold && (
        <>
          <div className="success no-print" role="status">
            {t('Sold. Order {number}, {paid}. {change}', { number: sold.sale.number, paid: paidText(sold.receipt.payments, shop.currency), change: change && Number(change) > 0 && <strong>{t('Give {change} back.', { change: formatMoney(change, shop.currency) })}{' '}</strong> })}
            <button type="button" className="secondary" onClick={() => window.print()}>
              {t('Print the receipt')}
            </button>
          </div>
          <div className="print-only">
            <Receipt order={sold.receipt} texts={{ paper: list.receiptPaper, header: list.receiptHeader, footer: list.receiptFooter }} />
          </div>
        </>
      )}
      <form
        onKeyDown={keepEnter}
        className="no-print"
        onSubmit={(e) => {
          e.preventDefault()
          sell()
        }}
      >
        <fieldset className="counter" disabled={busy} style={{ border: 0, padding: 0, margin: 0 }}>
          <div className="shelf">
            {shifts.length > 1 ? (
              <Field label={t('Cash register')}>
                <select value={shiftId} onChange={(e) => setShiftId(e.target.value)} required>
                  <option value="">{t('Choose…')}</option>
                  {shifts.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.register}
                    </option>
                  ))}
                </select>
              </Field>
            ) : (
              <p className={shifts.length === 0 ? 'warning' : 'muted'}>
                {shifts.length === 0 ? t('No cash shift was open when the connection was lost. You can sell, and somebody has to look at these sales later.') : t('Cash register: {register}', { register: shifts[0]!.register })}
              </p>
            )}
            <HeldSales locationId={list.locationId} cart={cart} onChange={changeCart} find={prices.find} payment={payment} onSwap={() => setConfirmed([])} isScanning={isScanning} />
            <CartPicker cart={cart} onChange={changeCart} onScanning={setIsScanning} catalog={prices} locationId={list.locationId} offline={prices} />
            <ProductTiles items={prices.items} cart={cart} onChoose={(item) => changeCart((now) => addToCart(now, item))} />
          </div>
          <SaleSlip
            cart={cart}
            onChange={changeCart}
            catalog={prices}
            locationId={list.locationId}
            offline={prices}
            quote={quote}
            confirmed={confirmed}
            onConfirm={setConfirmed}
            error={problem ?? error}
            payment={payment}
            account={list.transferAccount === undefined ? 'unknown' : list.transferAccount}
            isReady={Boolean(quote) && !isScanning && !needsReason && canSell}
          >
            {needsReason && <p className="muted">{t('Say why there is a discount.')}</p>}
          </SaleSlip>
        </fieldset>
      </form>
    </>
  )
}
