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
import { describeExtras, isOutdated, lineKey, missingExtras, priceWith, type ExtraGroup } from '../../shared/lib/extras'
import { formatMoney, shopName } from '../../shared/lib/format'
import { local, readStored, store } from '../../shared/lib/storage'
import { ErrorBox } from '../../shared/ui/error-box'
import { ExtrasFields } from '../../shared/ui/extras-fields'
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
  const [hasEnded, setHasEnded] = useState(false)
  const ids = sent.map((s) => s.id).join('&id=')
  const reload = useCallback(async () => {
    try {
      const found = await api.get<Answer[]>(`/tables/${code}/requests?id=${ids}`)
      setKnown(Object.fromEntries(found.map((a) => [a.id, a])))
    } catch (e) {
      // Somebody replaced the code while the guests waited. After anything else, it asks again soon.
      if (e instanceof ApiError && e.status === 404) setHasEnded(true)
    }
  }, [code, ids])
  useEffect(() => void reload(), [reload])
  // A phone in a pocket rests, and nobody asks when everything has an answer.
  usePolling(reload, 8_000, !hasEnded && sent.some((s) => (known[s.id]?.status ?? 'Waiting') === 'Waiting'))
  return (
    <section className="table-sent" aria-label={t('What you ordered')} aria-live="polite">
      <h2>{t('What you ordered')}</h2>
      {hasEnded && <p className="notice">{t('This code does not work any more. Please ask at the counter about your order.')}</p>}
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

/** Phones often open a new tab for every scan, so all tabs of a table share what they know. */
function useShared<T>(key: string) {
  const read = useCallback(() => readStored<T[]>(local, key) ?? [], [key])
  const [value, setValue] = useState(read)
  useEffect(() => {
    const update = (e: StorageEvent) => e.key === key && setValue(read())
    window.addEventListener('storage', update)
    return () => window.removeEventListener('storage', update)
  }, [key, read])
  const change = useCallback((update: (now: T[]) => T[]) => setValue((now) => {
    const next = update(now)
    store(local, key, next)
    return next
  }), [key])
  return [value, change] as const
}

/** The menu for guests who scanned the code on their table (rule 5.24). */
export function TablePage({ code }: { code: string }) {
  const path = encodeURIComponent(code)
  const { data: menu, error, reload } = useLoad<Menu>(`/tables/${path}`)
  const { front } = useShop()
  const [lines, change] = useShared<Line>(`anyshop.table.${code}`)
  const [allSent, changeSent] = useShared<Sent>(`anyshop.table-sent.${code}`)
  const sent = allSent.filter((s) => Date.now() - s.at < remembered)
  const [choosing, setChoosing] = useState<MenuProduct>()
  const request = useSafeSubmit<Body, void>(`table ${code}`, `/tables/${path}/requests`, { isPersonal: true })
  useTitle(menu?.table)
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

  const find = (variantId: string) => {
    const product = menu.products.find((p) => p.variants.some((v) => v.id === variantId))
    const variant = product?.variants.find((v) => v.id === variantId)
    return product && variant && { product, variant }
  }
  const describe = (line: { variantId: string; extras: string[]; note?: string | null }) => {
    const { product, variant } = find(line.variantId) ?? {}
    return product && variant ? [product.name, variant.options, describeExtras(product.extras, line.extras), line.note && `“${line.note}”`].filter(Boolean).join(', ') : t('Not on the menu any more')
  }
  const chosen = lines.map((line) => {
    const { product, variant } = find(line.variantId) ?? {}
    // The menu can change between two visits. The guests decide what to do then.
    const isGone = !product || !variant || variant.isSoldOut || isOutdated(product.extras, line.extras) || missingExtras(product.extras, line.extras).length > 0
    return { line, text: describe(line), isGone, price: isGone ? '0' : times(priceWith(variant.price, product.extras, line.extras), line.quantity) }
  })
  const total = addAmounts(chosen.map((c) => c.price))
  const add = (line: Line) =>
    change((now) => {
      const same = now.find((l) => lineKey(l) === lineKey(line) && l.quantity + line.quantity <= most)
      return same ? now.map((l) => (l === same ? { ...l, quantity: l.quantity + line.quantity } : l)) : [...now, line]
    })
  const done = (_: void, body: Body) => {
    changeSent((now) => [{ id: (body as Body & { id: string }).id, at: Date.now(), texts: body.lines.map((l) => `${l.quantity} × ${describe(l)}`) }, ...now].slice(0, 20))
    // Something that was added since then stays.
    change((now) => {
      const gone = [...body.lines]
      return now.filter((line) => {
        const i = gone.findIndex((l) => lineKey({ ...l, note: l.note ?? '' }) === lineKey(line) && Number(l.quantity) === line.quantity)
        if (i >= 0) gone.splice(i, 1)
        return i < 0
      })
    })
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
        {request.unanswered && (
          <div className="notice" role="alert">
            <h2>{t('Did your order arrive?')}</h2>
            <p>{t('The connection broke while you were ordering, so we do not know. Send it again: it never becomes a second order.')}</p>
            <p>
              <button type="button" className="button" onClick={() => void request.retry(done)}>
                {t('Send again')}
              </button>{' '}
              <button type="button" className="plain" onClick={request.discard}>
                {t('Forget it')}
              </button>
            </p>
          </div>
        )}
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
            {chosen.map(({ line, text, price, isGone }, i) => (
              <li key={i}>
                <span>
                  {line.quantity} × {text}
                </span>
                <strong>{isGone ? t('Not available now') : formatMoney(price)}</strong>
                <button type="button" className="plain" aria-label={t('Remove {name}', { name: text })} onClick={() => change((now) => now.filter((l) => l !== line))}>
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
          <button className="button wide" disabled={request.busy || request.unanswered || chosen.some((c) => c.isGone)}>
            {chosen.some((c) => c.isGone) ? t('Remove what is not available') : t('Send the order, {total}', { total: formatMoney(total) })}
          </button>
          <p className="muted">{menu.pricesIncludeTax ? t('You pay later, at the counter.') : t('You pay later, at the counter. The bill also has the tax.')}</p>
        </form>
      )}
      {choosing && <ChooseDialog key={choosing.id} product={choosing} onAdd={add} onClose={() => setChoosing(undefined)} />}
    </div>
  )
}
