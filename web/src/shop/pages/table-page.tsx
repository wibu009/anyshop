import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { BrightnessButton, LanguageChoice } from '../components/comfort'
import { ProductPicture } from '../components/picture'
import { useShop } from '../shop-context'
import { useTitle } from '../use-title'
import { api, ApiError } from '../../shared/api/client'
import type { Decimal } from '../../shared/api/types'
import { useLoad } from '../../shared/hooks/use-load'
import { usePolling } from '../../shared/hooks/use-polling'
import { useSafeSubmit } from '../../shared/hooks/use-safe-submit'
import { addAmounts } from '../../shared/lib/amounts'
import { describeExtras, lineKey, missingExtras, priceWith, type ExtraGroup } from '../../shared/lib/extras'
import { formatMoney, shopName } from '../../shared/lib/format'
import { local, readStored, store } from '../../shared/lib/storage'
import { ErrorBox } from '../../shared/ui/error-box'
import { ExtrasFields } from '../../shared/ui/extras-fields'
import { UnansweredNotice } from '../../shared/ui/unanswered-notice'
import { t } from '../../shared/i18n/t'

interface MenuProduct {
  id: string
  name: string
  description: string
  group: string
  imageId: string | null
  extras: ExtraGroup[]
  takesNote: boolean
  variants: { id: string; options: string; price: Decimal; isSoldOut: boolean }[]
}

interface Menu {
  table: string
  pricesIncludeTax: boolean
  products: MenuProduct[]
}

interface Line {
  variantId: string
  quantity: number
  extras: string[]
  note: string
}

/** What this phone asked for. The server only says what became of it. */
interface Sent {
  id: string
  at: number
  texts: string[]
}

interface Answer {
  id: string
  status: 'Waiting' | 'Accepted' | 'Refused'
  reason: string | null
}

interface Body {
  expectedTotal: string
  lines: { variantId: string; quantity: string; extras: string[]; note: string | null }[]
}

/** The server forgets it then too. */
const remembered = 6 * 3_600_000
const most = 20

const times = (amount: string, n: number) => addAmounts(Array.from({ length: n }, () => amount))

/** One product: its size, the extras, a note and how many. */
function ChooseDialog({ product, onAdd, onClose }: { product: MenuProduct; onAdd: (line: Line) => void; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const left = product.variants.filter((v) => !v.isSoldOut)
  const [variantId, setVariantId] = useState(left.length === 1 ? left[0]!.id : '')
  const [extras, setExtras] = useState<string[]>([])
  const [note, setNote] = useState('')
  const [quantity, setQuantity] = useState(1)
  const variant = product.variants.find((v) => v.id === variantId)
  const missing = [...(variant ? [] : [t('Size').toLowerCase()]), ...missingExtras(product.extras, extras).map((g) => g.name.toLowerCase())].join(', ')
  useEffect(() => dialog.current?.showModal(), [])
  return (
    <dialog ref={dialog} className="table-dialog" aria-label={product.name} onClose={onClose} onClick={(e) => e.target === dialog.current && dialog.current?.close()}>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (!variant || missing) return
          onAdd({ variantId, quantity, extras, note: note.trim() })
          dialog.current?.close()
        }}
      >
        <h2>{product.name}</h2>
        {product.description && <p className="muted">{product.description}</p>}
        {product.variants.length > 1 && (
          <fieldset className="choices">
            <legend>{t('Size')}</legend>
            {product.variants.map((v) => (
              <label key={v.id}>
                <input type="radio" name="variant" checked={v.id === variantId} disabled={v.isSoldOut} onChange={() => setVariantId(v.id)} />
                <span>
                  {v.options} · {v.isSoldOut ? t('Sold out') : formatMoney(v.price)}
                </span>
              </label>
            ))}
          </fieldset>
        )}
        <ExtrasFields groups={product.extras} chosen={extras} onChange={setExtras} note={product.takesNote ? { value: note, onChange: setNote } : undefined} />
        <div className="buy-row">
          <label className="amount">
            <span>{t('Quantity')}</span>
            <select value={quantity} onChange={(e) => setQuantity(Number(e.target.value))}>
              {Array.from({ length: most }, (_, i) => (
                <option key={i} value={i + 1}>
                  {i + 1}
                </option>
              ))}
            </select>
          </label>
          <button className="button" disabled={!variant || missing !== ''}>
            {missing ? t('Choose {missing}', { missing }) : t('Add for {price}', { price: formatMoney(times(priceWith(variant!.price, product.extras, extras), quantity)) })}
          </button>
        </div>
        <button type="button" className="plain" onClick={() => dialog.current?.close()}>
          {t('Close')}
        </button>
      </form>
    </dialog>
  )
}

const answers: Record<Answer['status'], string> = { Waiting: t('Waiting for an answer from the counter…'), Accepted: t('Accepted. It is on its way.'), Refused: t('This does not work, sorry.') }

/** What this phone asked for, with the answers of the counter. */
function SentOrders({ code, sent }: { code: string; sent: Sent[] }) {
  const [known, setKnown] = useState<Record<string, Answer>>({})
  const ids = sent.map((s) => s.id).join('&id=')
  const reload = useCallback(async () => {
    try {
      const found = await api.get<Answer[]>(`/tables/${code}/requests?id=${ids}`)
      setKnown(Object.fromEntries(found.map((a) => [a.id, a])))
    } catch {
      // It asks again soon.
    }
  }, [code, ids])
  useEffect(() => void reload(), [reload])
  // A phone in a pocket rests, and nobody asks when everything has an answer.
  usePolling(reload, 8_000, sent.some((s) => (known[s.id]?.status ?? 'Waiting') === 'Waiting'))
  return (
    <section className="table-sent" aria-label={t('What you ordered')} aria-live="polite">
      <h2>{t('What you ordered')}</h2>
      <ul>
        {sent.map((s) => {
          const answer = known[s.id]
          return (
            <li key={s.id} data-status={answer?.status ?? 'Waiting'}>
              <strong>{answers[answer?.status ?? 'Waiting']}</strong>
              {answer?.reason && <p>“{answer.reason}”</p>}
              {s.texts.map((text, i) => (
                <p key={i} className="muted">
                  {text}
                </p>
              ))}
            </li>
          )
        })}
      </ul>
    </section>
  )
}

/** The menu for guests who scanned the code on their table (rule 5.24). */
export function TablePage({ code }: { code: string }) {
  const path = encodeURIComponent(code)
  const { data: menu, error, reload } = useLoad<Menu>(`/tables/${path}`)
  const { front } = useShop()
  const cartKey = `anyshop.table.${code}`
  const sentKey = `anyshop.table-sent.${code}`
  const [lines, setLines] = useState<Line[]>(() => readStored<Line[]>(local, cartKey) ?? [])
  const [sent, setSent] = useState<Sent[]>(() => (readStored<Sent[]>(local, sentKey) ?? []).filter((s) => Date.now() - s.at < remembered))
  const [choosing, setChoosing] = useState<MenuProduct>()
  const request = useSafeSubmit<Body, void>(`table ${code}`, `/tables/${path}/requests`)
  useTitle(menu?.table)
  const change = (next: Line[]) => {
    setLines(next)
    store(local, cartKey, next)
  }
  const groups = useMemo(() => {
    const all = new Map<string, MenuProduct[]>()
    for (const product of menu?.products ?? []) all.set(product.group, [...(all.get(product.group) ?? []), product])
    return [...all]
  }, [menu])
  if (error) {
    const isGone = error instanceof ApiError && error.status === 404
    return (
      <div className="inner simple">
        <h1>{isGone ? t('This code does not work any more') : t('The shop does not answer')}</h1>
        <p>{isGone ? t('Please order at the counter.') : t('Check your connection and load the page again.')}</p>
      </div>
    )
  }
  if (!menu) return <div className="loading" aria-busy="true" />

  // What left the menu since the last visit is not in the list any more.
  const chosen = lines.flatMap((line) => {
    const product = menu.products.find((p) => p.variants.some((v) => v.id === line.variantId && !v.isSoldOut))
    const variant = product?.variants.find((v) => v.id === line.variantId)
    return product && variant ? [{ line, product, text: [product.name, variant.options, describeExtras(product.extras, line.extras), line.note && `“${line.note}”`].filter(Boolean).join(', '), price: times(priceWith(variant.price, product.extras, line.extras), line.quantity) }] : []
  })
  const total = addAmounts(chosen.map((c) => c.price))
  const add = (line: Line) => {
    const same = lines.find((l) => lineKey(l) === lineKey(line) && l.quantity + line.quantity <= most)
    change(same ? lines.map((l) => (l === same ? { ...l, quantity: l.quantity + line.quantity } : l)) : [...lines, line])
  }
  const done = (_: void, body: Body) => {
    const next = [{ id: (body as Body & { id: string }).id, at: Date.now(), texts: chosen.map((c) => `${c.line.quantity} × ${c.text}`) }, ...sent].slice(0, 20)
    setSent(next)
    store(local, sentKey, next)
    change([])
    window.scrollTo(0, 0)
  }
  return (
    <div className="table-page">
      <header className="inner table-head">
        <div>
          <p className="muted">{shopName()}</p>
          <h1>{menu.table}</h1>
        </div>
        <LanguageChoice />
        {front.theme.brightness !== false && <BrightnessButton />}
      </header>
      <div className="inner">
        {request.unanswered && <UnansweredNotice what={t('order')} onRetry={() => void request.retry(done)} onDiscard={request.discard} />}
        {sent.length > 0 && <SentOrders code={path} sent={sent} />}
        {groups.length === 0 && <p className="notice">{t('The menu is empty. Please order at the counter.')}</p>}
        {groups.map(([group, products]) => (
          <section key={group} aria-label={group}>
            <h2>{group}</h2>
            <ul className="table-menu">
              {products.map((product) => {
                const left = product.variants.filter((v) => !v.isSoldOut)
                const cheapest = [...product.variants].sort((a, b) => Number(a.price) - Number(b.price))[0]!
                return (
                  <li key={product.id}>
                    <button type="button" className="plain" disabled={left.length === 0} onClick={() => setChoosing(product)}>
                      <ProductPicture id={product.imageId ?? undefined} name={product.name} />
                      <span>
                        <strong>{product.name}</strong>
                        <span className="muted">{left.length === 0 ? t('Sold out') : product.variants.some((v) => v.price !== cheapest.price) ? t('from {price}', { price: formatMoney(cheapest.price) }) : formatMoney(cheapest.price)}</span>
                      </span>
                    </button>
                  </li>
                )
              })}
            </ul>
          </section>
        ))}
      </div>
      {chosen.length > 0 && (
        <form
          className="table-cart"
          aria-label={t('Your order')}
          onSubmit={(e) => {
            e.preventDefault()
            void request.submit({ expectedTotal: total, lines: chosen.map(({ line }) => ({ variantId: line.variantId, quantity: String(line.quantity), extras: line.extras, note: line.note || null })) }, done)
          }}
        >
          <ul>
            {chosen.map(({ line, text, price }, i) => (
              <li key={i}>
                <span>
                  {line.quantity} × {text}
                </span>
                <strong>{formatMoney(price)}</strong>
                <button type="button" className="plain" aria-label={t('Remove {name}', { name: text })} onClick={() => change(lines.filter((l) => l !== line))}>
                  {t('Remove')}
                </button>
              </li>
            ))}
          </ul>
          {/* A price or the menu changed: the list has to show it before somebody sends it again. */}
          <ErrorBox error={request.error} />
          {request.error instanceof ApiError && request.error.status === 409 && (
            <button type="button" className="button second wide" onClick={() => void reload()}>
              {t('Load the menu again')}
            </button>
          )}
          <button className="button wide" disabled={request.busy || request.unanswered}>
            {t('Send the order, {total}', { total: formatMoney(total) })}
          </button>
          <p className="muted">{menu.pricesIncludeTax ? t('You pay later, at the counter.') : t('You pay later, at the counter. The bill also has the tax.')}</p>
        </form>
      )}
      {choosing && <ChooseDialog key={choosing.id} product={choosing} onAdd={add} onClose={() => setChoosing(undefined)} />}
    </div>
  )
}
