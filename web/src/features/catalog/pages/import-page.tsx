import { useEffect, useRef, useState } from 'react'
import type { ProductType } from '../types'
import { can, useUser } from '../../account/user-context'
import type { Location } from '../../inventory/types'
import { api, ApiError } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

interface Preview {
  columns: { index: number; heading: string; field: string; example: string | null }[]
  lines: number
  newProducts: number
  newVariants: number
  changes: number
  unchanged: number
  stockLines: number
  skippedStock: number
  newCategories: string[]
  problemCount: number
  problems: { line: number; heading: string | null; message: string }[]
  effectCount: number
  effects: { line: number; sku: string; name: string; what: string; before: string | null; after: string | null; isOwn: boolean }[]
  fingerprint: string
}

const fields: Record<string, string> = {
  '': t('Does not matter'), type: t('Product type'), name: t('Name'), sku: t('SKU'), variant: t('SKU of the variant'), barcode: t('Barcode'), price: t('Price'), weight: t('Weight (g)'), category: t('Category'), description: t('Description'), online: t('In the web shop'),
  stock: t('Stock'), cost: t('Cost per piece'), serials: t('Serial numbers'), own: t('Its own option or attribute'),
}
const effects: Record<string, string> = {
  NewProduct: t('New product'), NewVariant: t('New variant'), Name: t('Name'), Price: t('Price'), Barcode: t('Barcode'), Weight: t('Weight (g)'), Category: t('Category'), Description: t('Description'), Online: t('In the web shop'), Stock: t('Stock'),
}
/**
 * How the headings of other systems name the fields in the language of the reader. The server knows the English ones. This is
 * a list of words for guessing, so another language may have other ones: only the field goes to the server.
 */
const headings: Record<string, string> = {
  type: t('type, product type#headings'), name: t('name, product name#headings'), sku: t('sku, product code#headings'), variant: t('variant sku#headings'), barcode: t('barcode#headings'), price: t('price, selling price#headings'), weight: t('weight, weight in grams#headings'), category: t('category, group#headings'),
  description: t('description#headings'), online: t('in the web shop, online#headings'), stock: t('stock, quantity#headings'), cost: t('cost, purchase price#headings'), serials: t('serial numbers#headings'),
}
const plain = (text: string) => text.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').replaceAll('đ', 'd').replace(/[^\p{L}\p{N}]/gu, '')

/** What the columns mean if the server did not know all of them. Nothing if there is nothing to add. */
function guessMore(columns: Preview['columns']) {
  const used = new Set(columns.map((c) => c.field))
  const found = columns.map((c) => {
    const field = c.field === '' && c.heading ? Object.keys(headings).find((key) => !used.has(key) && headings[key]!.split(',').some((word) => plain(word) === plain(c.heading))) : undefined
    if (field) used.add(field)
    return [c.index, field ?? c.field] as const
  })
  return found.some(([, field], i) => field !== columns[i]!.field) ? Object.fromEntries(found) : undefined
}

const mostBytes = 4_000_000
const minutes = 180_000

const readFile = (file: File) =>
  new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve(String(reader.result).replace(/^.*?,/, ''))
    reader.onerror = () => reject(new Error(t('This file cannot be read.')))
    reader.readAsDataURL(file)
  })

/** Products from a spreadsheet. Everything is shown before anything is saved. */
export function ImportPage() {
  const user = useUser()
  const types = useLoad<ProductType[]>('/product-types').data?.filter((x) => !x.isArchived)
  const locations = useLoad<Location[]>('/locations').data?.filter((l) => !l.isClosed)
  const input = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<{ name: string; content: string }>()
  const [columns, setColumns] = useState<Record<number, string>>()
  const [typeId, setTypeId] = useState('')
  const [locationId, setLocationId] = useState('')
  const [preview, setPreview] = useState<Preview>()
  const [done, setDone] = useState<{ newProducts: number; newVariants: number; changes: number }>()
  const [version, setVersion] = useState(0)
  const [isLooking, setIsLooking] = useState(false)
  const [problem, setProblem] = useState<unknown>()
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy: isSaving, error, run, setError } = useAction()
  const busy = isSaving || isLooking
  const usualType = typeId || (types?.length === 1 ? types[0]!.id : '')
  const body = file && { file: file.content, ...(columns && { columns }), ...(usualType && { productTypeId: usualType }), ...(locationId && { locationId }) }

  // Every change of what a column means changes the result. The version asks again although nothing changed here.
  const question = JSON.stringify(body && { ...body, file: file.name })
  useEffect(() => {
    if (!body) return
    let current = true
    setIsLooking(true)
    setProblem(undefined)
    api
      .post<Preview>('/products/import/preview', body, minutes)
      .then(
        (result) => {
          if (!current) return
          const guess = columns ? undefined : guessMore(result.columns)
          if (guess) setColumns(guess)
          else setPreview(result)
        },
        (e: unknown) => current && setProblem(e),
      )
      .finally(() => current && setIsLooking(false))
    // Whoever chooses something else while this is on its way wants the answer to the new question.
    return () => {
      current = false
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- The question says everything about the body.
  }, [question, version])
  // Kept while the question stays the same, so sending it again after a lost answer does nothing twice.
  useEffect(() => setId(crypto.randomUUID()), [question])

  const choose = (chosen?: File) => {
    if (!chosen) return
    setDone(undefined)
    setPreview(undefined)
    setColumns(undefined)
    setProblem(undefined)
    if (chosen.size > mostBytes) {
      setFile(undefined)
      setError(new Error(t('The file is larger than 4 MB. Split it into several files.')))
      return
    }
    void run(async () => {
      setFile({ name: chosen.name, content: await readFile(chosen) })
      setVersion((n) => n + 1)
    })
  }
  const save = () =>
    void run(async () => {
      try {
        setDone(await api.post('/products/import', { ...body, id, fileName: file?.name.slice(0, 200), expected: preview?.fingerprint }, minutes))
      } catch (e) {
        // The person has to look at the new preview before trying again.
        if (e instanceof ApiError && e.code === 'import_changed') setVersion((n) => n + 1)
        throw e
      }
      setFile(undefined)
      setPreview(undefined)
    })
  const hasStock = preview?.columns.some((c) => c.field === 'stock' || c.field === 'serials')
  return (
    <>
      <h1>{t('Import and export')}</h1>
      <p className="muted">{t('Bring your products along from Excel, Google Sheets or another shop system, or change many prices at once. Nothing is saved before you have seen what happens.')}</p>
      <div className="tools">
        <button type="button" disabled={isSaving} onClick={() => input.current?.click()}>
          {t('Choose a file')}
        </button>
        <a className="button secondary" href="/api/products/export?template=true" download>
          {t('An empty table to fill in')}
        </a>
        <a className="button secondary" href="/api/products/export" download>
          {t('All products as a file')}
        </a>
      </div>
      <input
        ref={input}
        type="file"
        accept=".xlsx,.csv,.tsv,.txt"
        hidden
        aria-label={t('File with products')}
        onChange={(e) => {
          choose(e.target.files?.[0])
          e.target.value = ''
        }}
      />
      {done && (
        <div className="success" role="status">
          {t('{products} new products with {variants} variants, {changes} changed.', { products: formatNumber(String(done.newProducts)), variants: formatNumber(String(done.newVariants)), changes: formatNumber(String(done.changes)) })}{' '}
          <a href="#/stock">{t('See stock')}</a>, <a href="#/labels">{t('Print labels')}</a>
        </div>
      )}
      {file && (
        <div className="card wide">
          <h2>{file.name}</h2>
          <div className="row">
            {types && types.length > 1 && (
              <Field label={t('Product type of lines that name none')}>
                <select value={typeId} onChange={(e) => setTypeId(e.target.value)}>
                  <option value="">{t('Choose…')}</option>
                  {types.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.name}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            {hasStock && can(user, 'ReceiveGoods') && (
              <Field label={t('Where the stock in the file is')}>
                <select value={locationId} onChange={(e) => setLocationId(e.target.value)}>
                  <option value="">{t('Do not take the stock')}</option>
                  {locations?.map((l) => (
                    <option key={l.id} value={l.id}>
                      {l.name}
                    </option>
                  ))}
                </select>
              </Field>
            )}
          </div>
          {preview && (
            <details open={preview.columns.some((c) => c.field === '' && c.example)}>
              <summary>{t('What the columns mean')}</summary>
              <div className="table">
                <table>
                  <thead>
                    <tr>
                      <th>{t('Column')}</th>
                      <th>{t('Example')}</th>
                      <th>{t('Meaning')}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {preview.columns
                      .filter((c) => c.heading || c.example)
                      .map((c) => (
                        <tr key={c.index}>
                          <td>{c.heading}</td>
                          <td className="muted">{c.example?.slice(0, 60)}</td>
                          <td>
                            <select
                              aria-label={t('Meaning of {column}', { column: c.heading || String(c.index + 1) })}
                              value={columns?.[c.index] ?? c.field}
                              onChange={(e) => setColumns((all) => ({ ...Object.fromEntries(preview.columns.map((x) => [x.index, x.field])), ...all, [c.index]: e.target.value }))}
                            >
                              {Object.entries(fields).map(([key, name]) => (
                                <option key={key} value={key}>
                                  {name}
                                </option>
                              ))}
                            </select>
                          </td>
                        </tr>
                      ))}
                  </tbody>
                </table>
              </div>
            </details>
          )}
          {busy && <p role="status">{t('Reading the file…')}</p>}
          {preview && !busy && <Result preview={preview} takesStock={locationId !== ''} hasStock={hasStock === true} />}
          {preview && (
            <button type="button" disabled={busy || preview.problemCount > 0 || preview.effectCount + preview.newCategories.length === 0} onClick={save}>
              {t('Import it')}
            </button>
          )}
        </div>
      )}
      <ErrorBox error={error ?? problem} />
    </>
  )
}

function Result({ preview, takesStock, hasStock }: { preview: Preview; takesStock: boolean; hasStock: boolean }) {
  const number = (value: number) => formatNumber(String(value))
  return (
    <>
      <h3>{t('What happens')}</h3>
      <ul>
        <li>{t('{lines} lines with products', { lines: number(preview.lines) })}</li>
        <li>{t('{products} new products with {variants} new variants', { products: number(preview.newProducts), variants: number(preview.newVariants) })}</li>
        <li>{t('{changes} products change, {unchanged} stay as they are', { changes: number(preview.changes), unchanged: number(preview.unchanged) })}</li>
        {preview.newCategories.length > 0 && <li>{t('New categories: {names}', { names: preview.newCategories.slice(0, 20).join(', ') })}</li>}
        {hasStock && !takesStock && <li>{t('The stock in the file does not count. Choose a location to take it over for new products.')}</li>}
        {preview.stockLines > 0 && <li>{t('{count} new products get their first stock', { count: number(preview.stockLines) })}</li>}
        {preview.skippedStock > 0 && <li>{t('{count} lines have stock of products that are here already. It does not count, so nothing is there twice. Count the stock instead.', { count: number(preview.skippedStock) })}</li>}
      </ul>
      {preview.problemCount > 0 && (
        <>
          <h3>{t('{count} mistakes to correct in the file', { count: number(preview.problemCount) })}</h3>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th className="number">{t('Line')}</th>
                  <th>{t('Column')}</th>
                  <th>{t('Mistake')}</th>
                </tr>
              </thead>
              <tbody>
                {preview.problems.map((p, i) => (
                  <tr key={i}>
                    <td className="number">{p.line}</td>
                    <td>{p.heading}</td>
                    <td>{say(p.message)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
      {preview.effects.length > 0 && (
        <details open={preview.problemCount === 0}>
          <summary>{preview.effectCount > preview.effects.length ? t('The first {shown} of {count} changes', { shown: number(preview.effects.length), count: number(preview.effectCount) }) : t('All changes')}</summary>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th className="number">{t('Line')}</th>
                  <th>{t('Product')}</th>
                  <th>{t('What')}</th>
                  <th>{t('Before')}</th>
                  <th>{t('After')}</th>
                </tr>
              </thead>
              <tbody>
                {preview.effects.map((e, i) => (
                  <tr key={i}>
                    <td className="number">{e.line}</td>
                    <td>
                      {e.name}
                      <div className="muted">{e.sku}</div>
                    </td>
                    <td>{e.isOwn ? e.what : (effects[e.what] ?? e.what)}</td>
                    <td>{e.before?.slice(0, 80)}</td>
                    <td>{e.after?.slice(0, 80)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </details>
      )}
    </>
  )
}
