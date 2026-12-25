import { AmountField } from '../components/amount-field'
import { formatPrice } from '../../shared/lib/units'
import { setQuantity, useCart, type CartItem } from '../cart'
import { setCode, useCode } from '../code'
import { GoesWith } from '../components/goes-with'
import { ProductPicture } from '../components/picture'
import { Link } from '../router'
import type { CartQuote } from '../types'
import { useQuote } from '../use-quote'
import { useTitle } from '../use-title'
import { lineKey } from '../../shared/lib/extras'
import { subtractAmount } from '../../shared/lib/amounts'
import { formatDate, formatMoney } from '../../shared/lib/format'
import { CodeField } from '../../shared/ui/code-field'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

/** How much is missing until nobody pays for the delivery. */
function FreeDelivery({ quote }: { quote: CartQuote }) {
  if (!quote.freeDeliveryFrom || !quote.deliveryMethods.includes('Delivery')) return null
  const isFree = Number(quote.goodsTotal) >= Number(quote.freeDeliveryFrom)
  const part = Math.min(100, (Number(quote.goodsTotal) / Number(quote.freeDeliveryFrom)) * 100)
  return (
    <div className="free-delivery">
      <p>{isFree ? t('The delivery is free.') : t('{freeDeliveryFrom} more, and the delivery is free.', { freeDeliveryFrom: formatMoney(subtractAmount(quote.freeDeliveryFrom, quote.goodsTotal), quote.currency) })}</p>
      <span aria-hidden="true">
        <i style={{ width: `${part}%` }} />
      </span>
    </div>
  )
}

export function Totals({ quote, showDelivery, isPickup }: { quote: CartQuote; showDelivery?: boolean; isPickup?: boolean }) {
  const money = (value: string) => formatMoney(value, quote.currency)
  return (
    <>
      {quote.rules
        .filter((rule) => rule.do === 'Remind')
        .map((rule) => (
          <p className="notice" key={rule.key}>
            {rule.text}
          </p>
        ))}
      <dl className="totals">
        <div>
          <dt>{t('Products')}</dt>
          <dd>{money(quote.goodsTotal)}</dd>
        </div>
        {quote.rules
          .filter((rule) => rule.amount !== '0')
          .map((rule) => (
            <div className="saved" key={rule.key}>
              <dt>{t('{name}, already taken off', { name: rule.name })}</dt>
              <dd>−{money(rule.amount)}</dd>
            </div>
          ))}
        {showDelivery && (
          <div>
            <dt>{t('Delivery')}</dt>
            <dd>{quote.isDeliveryFree || (quote.deliveryFee === '0' && !quote.needsPlace) ? t('Free') : quote.needsPlace ? t('After you choose the ward') : money(quote.deliveryFee)}</dd>
          </div>
        )}
        <div className="sum">
          <dt>{t('Total')}</dt>
          <dd>{money(showDelivery ? quote.total : quote.goodsTotal)}</dd>
        </div>
        {quote.tax !== '0' && (
          <div className="muted">
            <dt>{t('With tax')}</dt>
            <dd>{money(quote.tax)}</dd>
          </div>
        )}
      </dl>
      {!isPickup && <FreeDelivery quote={quote} />}
    </>
  )
}

function Line({ item, line, quote }: { item: CartItem; line?: CartQuote['lines'][number]; quote?: CartQuote }) {
  const name = [item.name, item.options].filter(Boolean).join(', ')
  const most = Math.max(Number(line?.available ?? item.quantity), item.quantity)
  return (
    <li className="cart-line">
      <Link href={`/product/${item.slug}`} tabIndex={-1} aria-hidden="true">
        <ProductPicture id={item.imageId ?? undefined} name={item.name} />
      </Link>
      <div>
        <Link href={`/product/${item.slug}`}>{item.name}</Link>
        {item.options && <p className="muted">{item.options}</p>}
        {item.note && <p className="muted">“{item.note}”</p>}
        {line?.expectedOn && <p className="muted">{t('Not there yet. It should come on {day}.', { day: formatDate(line.expectedOn) })}</p>}
        {line && (line.productName ? <p>{formatPrice(line.unitPrice, line.unit, quote!.currency)}</p> : <p className="error">{t('Not sold here any more')}</p>)}
      </div>
      <div className="cart-amount">
        <label>
          <span className="hidden">{t('Quantity of {name}', { name })}</span>
          <AmountField unit={line?.unit ?? item.unit} value={item.quantity} most={most} onChange={(quantity) => setQuantity(item, quantity)} />
        </label>
        <button type="button" className="plain" onClick={() => setQuantity(item, 0)} aria-label={t('Remove {name}', { name })}>
          {t('Remove')}
        </button>
      </div>
      <strong className="line-total">{line && formatMoney(line.lineTotal, quote!.currency)}</strong>
    </li>
  )
}

export function CartPage() {
  const items = useCart()
  const code = useCode()
  const { quote, error } = useQuote(items, undefined, undefined, code)
  useTitle(t('Cart'))
  if (items.length === 0) {
    return (
      <div className="inner simple">
        <h1>{t('Your cart is empty')}</h1>
        <Link className="button" href="/products">
          {t('Look around')}
        </Link>
      </div>
    )
  }
  return (
    <div className="inner cart-page">
      <h1>{t('Cart')}</h1>
      <div className="two-columns">
        <ul className="cart-lines">
          {items.map((item, index) => {
            // In the same order. Right after a line was removed, the old quote still has it.
            const line = quote?.lines[index]
            return <Line key={lineKey(item)} item={item} line={line?.variantId === item.variantId ? line : undefined} quote={quote} />
          })}
        </ul>
        <aside className="panel">
          <ErrorBox error={error} />
          {quote?.problems.map((problem) => (
            <p className="notice" role="alert" key={problem}>
              {problem}
            </p>
          ))}
          {quote && <Totals quote={quote} />}
          <CodeField code={code} onChange={setCode} problem={quote?.codeProblem} name={quote?.rules.find((r) => r.code)?.name} />
          {quote && quote.problems.length === 0 && !quote.codeProblem ? (
            <Link className="button wide" href="/checkout">
              {t('Order now')}
            </Link>
          ) : (
            <button type="button" className="button wide" disabled>
              {t('Order now')}
            </button>
          )}
          <p className="muted">{t('You do not need an account.')}</p>
        </aside>
      </div>
      <GoesWith variantIds={items.map((i) => i.variantId)} hide={items.map((i) => i.slug)} />
    </div>
  )
}
