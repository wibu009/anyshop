import { useState } from 'react'
import { CategorySelect, isIn, useCategories } from '../category-select'
import { useCatalog, type CatalogItem } from '../use-catalog'
import { useShelf } from '../use-shelf'
import type { Location, StockLevel } from '../../inventory/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, shopCurrency, shopName } from '../../../shared/lib/format'
import { local, readStored, store } from '../../../shared/lib/storage'
import { code128 } from '../../../shared/lib/code-128'
import { Barcode } from '../../../shared/ui/barcode'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

interface Paper {
  name: string
  /** In millimeters. */
  width: number
  height: number
  /** How many are beside and below each other on a sheet. Without it, a roll. */
  sheet?: [columns: number, rows: number]
}

const papers: Record<string, Paper> = {
  'a4-24': { name: t('A4 sheet, 24 labels (70 × 37 mm)'), width: 70, height: 37, sheet: [3, 8] },
  'a4-40': { name: t('A4 sheet, 40 labels (52.5 × 29.7 mm)'), width: 52.5, height: 29.7, sheet: [4, 10] },
  'a4-65': { name: t('A4 sheet, 65 labels (38 × 21 mm)'), width: 38, height: 21.1, sheet: [5, 13] },
  'roll-50': { name: t('Roll, 50 × 30 mm'), width: 50, height: 30 },
  'roll-40': { name: t('Roll, 40 × 30 mm'), width: 40, height: 30 },
  'roll-35': { name: t('Roll, 35 × 22 mm'), width: 35, height: 22 },
}
const most = 2000
const key = 'anyshop.labels'

/** Counts from the address, such as those of the goods that just arrived. */
function readCounts(text?: string) {
  const counts: Record<string, string> = {}
  for (const [id, n] of (text ?? '').split(',').map((part) => part.split('~')))
    // One product can have several lines, for example with other costs.
    if (id && /^\d{1,4}$/.test(n ?? '')) counts[id] = String(Number(counts[id] ?? 0) + Number(n))
  return counts
}

/** In millimeters. Cheap printers have dots of 0.125, and scanners need the thinnest bar to be a bit wider than one of them. */
const thinnest = 0.19
const isTooThin = (item: CatalogItem, paper: Paper) => {
  const bars = code128(item.barcode ?? item.sku)
  return bars !== undefined && (paper.width - 4) / (bars.reduce((sum, part) => sum + part, 0) + 20) < thinnest
}

/** The printer needs the size of the paper, not of the page on the screen. */
const pageStyle = ({ sheet, width, height }: Paper) => `@media print { @page { size: ${sheet ? 'A4' : `${width}mm ${height}mm`}; margin: 0; } }`

function Label({ item, hasName, hasPrice, hasSku }: { item: CatalogItem; hasName: boolean; hasPrice: boolean; hasSku: boolean }) {
  // The counter also finds a product by its SKU, so every product can have a label.
  const code = item.barcode ?? item.sku
  return (
    <div className="label">
      {hasName && <span className="label-name">{item.name}</span>}
      <Barcode text={code} />
      <span className="label-code">{hasSku && item.barcode ? `${code}  ${item.sku}` : code}</span>
      {hasPrice && <strong>{formatMoney(item.price, shopCurrency())}</strong>}
    </div>
  )
}

/** Labels with a barcode and the price, for the shelf or the product. The browser prints them, so any printer works. */
export function LabelsPage({ chosen }: { chosen?: string }) {
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const [chosenLocation, setChosenLocation] = useState<string>()
  // Somebody with one location prints for its shelves.
  const locationId = chosenLocation ?? (locations.data?.length === 1 ? locations.data[0]!.id : '')
  const shelf = useShelf(catalog.items, locationId)
  const categories = useCategories()
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const [counts, setCounts] = useState<Record<string, string>>(() => readCounts(chosen))
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [settings, setSettings] = useState(() => ({ paper: 'a4-24', hasName: true, hasPrice: true, hasSku: false, ...readStored<object>(local, key) }))
  const [used, setUsed] = useState('')
  const paper = papers[settings.paper] ?? papers['a4-24']!
  const change = (patch: Partial<typeof settings>) => {
    const next = { ...settings, ...patch }
    setSettings(next)
    store(local, key, next)
  }
  const words = text.toLowerCase().split(/\s+/).filter(Boolean)
  const items = shelf.items.filter((i) => !i.isArchived)
  const found = items.filter((i) => (counts[i.id] ?? '0') !== '0' || (isIn(categories.data ?? [], i.product.categoryId, categoryId) && words.every((word) => `${i.name} ${i.sku} ${i.barcode ?? ''}`.toLowerCase().includes(word))))
  const labels = items.flatMap((item) => Array.from({ length: Math.min(most, Number(counts[item.id]) || 0) }, (_, i) => ({ item, i }))).slice(0, most)
  const inStock = (id: string) => Math.max(0, Math.floor(levels.data?.filter((l) => l.variantId === id).reduce((sum, l) => sum + Number(l.onHand), 0) ?? 0))
  const thin = items.filter((i) => Number(counts[i.id]) > 0 && isTooThin(i, paper))
  const empty = paper.sheet ? Math.min(paper.sheet[0] * paper.sheet[1] - 1, Math.max(0, Number(used) || 0)) : 0
  const perPage = paper.sheet ? paper.sheet[0] * paper.sheet[1] : 1
  const cells = [...Array.from({ length: empty }, () => undefined), ...labels]
  const pages = Array.from({ length: Math.ceil(cells.length / perPage) }, (_, i) => cells.slice(i * perPage, (i + 1) * perPage))
  return (
    <>
      <style>{pageStyle(paper)}</style>
      <div className="no-print">
        <h1>{t('Labels')}</h1>
        <p className="muted">{t('For products without a barcode, the label shows the SKU as bars, and the scanner finds the product by it. Print one first and scan it before you print many.')}</p>
        <ErrorBox error={catalog.error ?? levels.error ?? locations.error ?? shelf.error} />
        <div className="card wide">
          <div className="row">
            <Field label={t('Paper')}>
              <select value={settings.paper} onChange={(e) => change({ paper: e.target.value })}>
                {Object.entries(papers).map(([id, p]) => (
                  <option key={id} value={id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </Field>
            {locations.data && locations.data.length > 1 && (
              <Field label={t('Prices of')}>
                <select value={locationId} onChange={(e) => setChosenLocation(e.target.value)}>
                  <option value="">{t('The normal prices')}</option>
                  {locations.data.map((location) => (
                    <option key={location.id} value={location.id}>
                      {location.name}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            {paper.sheet && (
              <Field label={t('Labels that are missing on the first sheet')}>
                <input type="number" min={0} max={perPage - 1} value={used} onChange={(e) => setUsed(e.target.value)} placeholder="0" />
              </Field>
            )}
          </div>
          <p className="tools">
            <label>
              <input type="checkbox" checked={settings.hasName} onChange={(e) => change({ hasName: e.target.checked })} />{' '}{t('Name')}
            </label>
            <label>
              <input type="checkbox" checked={settings.hasPrice} onChange={(e) => change({ hasPrice: e.target.checked })} />{' '}{t('Price')}
            </label>
            <label>
              <input type="checkbox" checked={settings.hasSku} onChange={(e) => change({ hasSku: e.target.checked })} />{' '}{t('SKU next to the barcode')}
            </label>
          </p>
          <p>
            <button type="button" disabled={labels.length === 0 || (settings.hasPrice && (!locations.data || !shelf.isKnown))} onClick={() => window.print()}>
              {t('Print {count} labels', { count: labels.length })}
            </button>{' '}
            {labels.length > 0 && (
              <button type="button" className="secondary" onClick={() => setCounts({})}>
                {t('Start again')}
              </button>
            )}
          </p>
          {thin.length > 0 && <p className="warning">{t('The bars of {names} are very thin on this paper, so a scanner may not read them. Choose a larger label, or give the product a short barcode.', { names: thin.slice(0, 5).map((i) => i.name).join('; ') })}</p>}
          {labels.length >= most && <p className="warning">{t('At most {most} labels at once.', { most })}</p>}
        </div>
        <div className="row">
          <Field label={t('Find a product')}>
            <input type="search" value={text} onChange={(e) => setText(e.target.value)} />
          </Field>
          <CategorySelect value={categoryId} onChange={setCategoryId} none={t('All categories')} />
        </div>
        <p>
          <button type="button" className="secondary" onClick={() => setCounts((all) => ({ ...all, ...Object.fromEntries(found.map((i) => [i.id, '1'])) }))}>
            {t('One of each in this list')}
          </button>{' '}
          <button type="button" className="secondary" onClick={() => setCounts((all) => ({ ...all, ...Object.fromEntries(found.filter((i) => i.hasStock).map((i) => [i.id, String(inStock(i.id))])) }))}>
            {t('As many as in stock')}
          </button>
        </p>
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Product')}</th>
                <th>{t('Barcode')}</th>
                <th className="number">{t('Price')}</th>
                <th className="number">{t('In stock')}</th>
                <th className="number">{t('Labels')}</th>
              </tr>
            </thead>
            <tbody>
              {found.slice(0, 200).map((i) => (
                <tr key={i.id}>
                  <td>
                    {i.name}
                    <div className="muted">{i.sku}</div>
                  </td>
                  <td>{i.barcode ?? '—'}</td>
                  <td className="number">{formatMoney(i.price)}</td>
                  <td className="number">{i.hasStock ? inStock(i.id) : <span className="muted">{i.isBundle ? t('Bundle') : t('Made to order')}</span>}</td>
                  <td className="number">
                    <input
                      type="number"
                      min={0}
                      max={most}
                      aria-label={t('Labels for {name}', { name: i.name })}
                      value={counts[i.id] ?? ''}
                      onChange={(e) => setCounts((all) => ({ ...all, [i.id]: e.target.value }))}
                      placeholder="0"
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {found.length > 200 && <p className="muted">{t('{found} more. Type a few letters.', { found: found.length - 200 })}</p>}
        {labels.length > 0 && <h2>{t('This is how they look')}</h2>}
      </div>
      <div className="labels" aria-label={shopName()} role="region" style={{ '--label-width': `${paper.width}mm`, '--label-height': `${paper.height}mm`, '--label-columns': paper.sheet?.[0] ?? 1, '--label-rows': paper.sheet?.[1] ?? 1 } as React.CSSProperties}>
        {pages.map((page, n) => (
          <div key={n} className="label-page" data-sheet={paper.sheet ? 'true' : undefined}>
            {page.map((cell, i) => (cell ? <Label key={i} item={cell.item} {...settings} /> : <div key={i} className="label" />))}
          </div>
        ))}
      </div>
    </>
  )
}
