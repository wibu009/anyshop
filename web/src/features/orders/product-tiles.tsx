import { formatPrice, readQuantity, roundQuantity } from '../../shared/lib/units'
import { useState } from 'react'
import type { Cart, SellItem } from './cart'
import { isIn, useCategories } from '../catalog/category-select'
import { pictureUrl } from '../design/pictures'
import { formatMoney } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

const plain = (text: string) => text.toLowerCase().replaceAll('đ', 'd').normalize('NFD').replace(/[\u0300-\u036f]/g, '')

/** For products without a barcode: find them with a few letters, and tap. */
export function ProductTiles({ items, cart, onChoose, most = 24 }: { items: SellItem[]; cart?: Cart; onChoose: (item: SellItem) => void; most?: number }) {
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState('')
  // A till without a connection has none, and then shows everything.
  const categories = useCategories().data ?? []
  const words = plain(text).split(/\s+/).filter(Boolean)
  const found = items.filter((item) => !item.isArchived && isIn(categories, item.product.categoryId ?? null, categoryId) && words.every((word) => plain(`${item.name} ${item.sku}`).includes(word)))
  return (
    <section aria-label={t('Products to tap')}>
      <input type="search" aria-label={t('Find a product to tap')} placeholder={t('Find a product')} value={text} onChange={(e) => setText(e.target.value)} onKeyDown={(e) => {
          if (e.key !== 'Enter') return
          e.preventDefault()
          // Enter takes the only product that fits.
          if (words.length > 0 && found.length === 1) {
            onChoose(found[0]!)
            setText('')
          }
        }} />
      {categories.length > 0 && (
        <div className="tabs tile-shelves" role="group" aria-label={t('Category')}>
          {[{ id: '', path: t('All') }, ...categories].map((c) => (
            <button key={c.id} type="button" className="secondary" aria-pressed={categoryId === c.id} onClick={() => setCategoryId(c.id)}>
              {c.path}
            </button>
          ))}
        </div>
      )}
      <div className="tiles">
        {found.slice(0, most).map((item) => {
          const image = item.product.imageIds[0]
          const lines = cart?.lines.filter((l) => l.variantId === item.id) ?? []
          const chosen = item.hasSerials ? String(lines.length || '') : (lines.length > 1 ? String(roundQuantity(lines.reduce((sum, l) => sum + (Number(readQuantity(l.quantity)) || 0), 0))) : (lines[0]?.quantity ?? ''))
          return (
            <button key={item.id} type="button" className="tile" onClick={() => onChoose(item)}>
              {image ? <img src={pictureUrl(image)} alt="" loading="lazy" /> : <span className="letters" aria-hidden="true">{item.product.name.slice(0, 2)}</span>}
              {chosen && <span className="tile-count">{chosen}</span>}
              <span>{item.name}</span>
              <strong>
                {formatPrice(item.salePrice ?? item.price, item.unit)} {item.salePrice && (
                  <>
                    <span className="spoken">{t('instead of')}</span> <s className="muted">{formatMoney(item.price)}</s>
                  </>
                )}
              </strong>
            </button>
          )
        })}
      </div>
      {found.length > most && <p className="muted">{t('{found} more. Type a few letters.', { found: found.length - most })}</p>}
      {found.length === 0 && <p className="muted">{t('No product fits.')}</p>}
    </section>
  )
}
