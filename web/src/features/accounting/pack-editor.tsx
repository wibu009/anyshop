import { useState } from 'react'
import type { FigureDefinition, PackDefinition, SheetDefinition } from './types'
import { createDraft } from '../configuration/create-draft'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'

const values: Record<string, string> = {
  number: 'Row number', date: 'Day', month: 'Month', document: 'Document', kind: 'Kind', text: 'Description', partner: 'Partner', account: 'Account', product: 'Product', sku: 'SKU', net: 'Without tax',
  taxRate: 'Tax rate', tax: 'Tax', gross: 'With tax', in: 'In', out: 'Out', balance: 'Balance', quantityIn: 'Pieces in', quantityOut: 'Pieces out', quantityBalance: 'Pieces left',
}
const books = { sales: 'Sales', purchases: 'Purchases', expenses: 'Expenses', money: 'Money', goods: 'Goods' }
const rows = { line: 'One row for each entry', day: 'By day', month: 'By month', taxRate: 'By tax rate', kind: 'By kind', account: 'By account', product: 'By product' }
const sums = {
  'sales.net': 'Sales without tax', 'sales.tax': 'Tax on sales', 'sales.gross': 'Sales with tax', 'purchases.net': 'Purchases', 'expenses.net': 'Expenses without tax', 'expenses.tax': 'Tax in expenses',
  'expenses.gross': 'Expenses with tax', 'goods.sold': 'Cost of what was sold', 'goods.lost': 'Broken and lost goods', 'money.in': 'Money in', 'money.out': 'Money out',
}

const number = (text: string) => (text === '' ? undefined : Number(text))
const replace = <T,>(list: T[], index: number, next?: T) => (next === undefined ? list.filter((_, i) => i !== index) : list.map((item, i) => (i === index ? next : item)))

function Choice({ label, options, value, onChange }: { label: string; options: Record<string, string>; value: string; onChange: (value: string) => void }) {
  return (
    <select aria-label={label} value={value} onChange={(e) => onChange(e.target.value)}>
      {Object.entries(options).map(([key, name]) => (
        <option key={key} value={key}>
          {name}
        </option>
      ))}
    </select>
  )
}

/** Changes a set of books without code: titles, columns, rates and limits. */
export function PackEditor({ packKey, start, onCancel }: { packKey: string; start: PackDefinition; onCancel: () => void }) {
  const [pack, setPack] = useState(start)
  const { busy, error, run } = useAction()
  const change = (part: Partial<PackDefinition>) => setPack((now) => ({ ...now, ...part }))
  const setSheet = (i: number, sheet?: SheetDefinition) => change({ sheets: replace(pack.sheets, i, sheet) })
  const setFigure = (i: number, figure?: FigureDefinition) => change({ figures: replace(pack.figures, i, figure) })
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        void run(() => createDraft(`Change the books “${pack.name}”`.slice(0, 200), [{ section: 'books', key: packKey, value: { ...pack } }]))
      }}
    >
      <h1>Change “{start.name}”</h1>
      <p className="muted">Saved as a draft first. Every number still comes from the records of the shop: here you only decide how it is shown and which rates count.</p>
      <Field label="Name">
        <input value={pack.name} maxLength={120} required onChange={(e) => change({ name: e.target.value })} />
      </Field>
      <h2>Figures</h2>
      <div className="table pack-figures">
        <table>
          <thead>
            <tr>
              <th>Title</th>
              <th>Begins with</th>
              <th>Only above, in a year</th>
              <th>Percentage</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {pack.figures.map((figure, i) => (
              <tr key={figure.key}>
                <td>
                  <input aria-label={`Title of figure ${i + 1}`} value={figure.title} required maxLength={200} onChange={(e) => setFigure(i, { ...figure, title: e.target.value })} />
                </td>
                <td>
                  {figure.sum ? (
                    <Choice label={`Sum of figure ${i + 1}`} options={sums} value={figure.sum} onChange={(sum) => setFigure(i, { ...figure, sum })} />
                  ) : (
                    <span className="muted">
                      {[...(figure.add ?? []).map((k) => `+ ${pack.figures.find((f) => f.key === k)?.title ?? k}`), ...(figure.subtract ?? []).map((k) => `− ${pack.figures.find((f) => f.key === k)?.title ?? k}`)].join(' ')}
                    </span>
                  )}
                </td>
                <td>{figure.sum && <input type="number" min={0} step="any" aria-label={`Limit of figure ${i + 1}`} value={figure.above ?? ''} onChange={(e) => setFigure(i, { ...figure, above: number(e.target.value) })} />}</td>
                <td>
                  <input type="number" step="any" aria-label={`Percentage of figure ${i + 1}`} value={figure.percent ?? ''} onChange={(e) => setFigure(i, { ...figure, percent: number(e.target.value) })} />
                </td>
                <td>
                  <button type="button" className="plain" aria-label={`Remove figure ${i + 1}`} onClick={() => setFigure(i)}>
                    Remove
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <button type="button" className="secondary" onClick={() => change({ figures: [...pack.figures, { key: `f${Date.now().toString(36)}`, title: 'New figure', sum: 'sales.net' }] })}>
        Add a figure
      </button>
      {pack.sheets.map((sheet, i) => (
        <section key={i}>
          <h2>Sheet {i + 1}</h2>
          <div className="row">
            <Field label="Title">
              <input value={sheet.title} required maxLength={120} onChange={(e) => setSheet(i, { ...sheet, title: e.target.value })} />
            </Field>
            <Field label="Shows">
              <Choice label={`Book of sheet ${i + 1}`} options={books} value={sheet.book} onChange={(book) => setSheet(i, { title: sheet.title, by: 'line', columns: sheet.columns, book })} />
            </Field>
            <Field label="Rows">
              <Choice label={`Rows of sheet ${i + 1}`} options={rows} value={sheet.by} onChange={(by) => setSheet(i, { ...sheet, by })} />
            </Field>
          </div>
          <div className="pack-columns">
            {sheet.columns.map((column, c) => (
              <div key={c}>
                <input aria-label={`Title of column ${c + 1}`} value={column.title} maxLength={120} onChange={(e) => setSheet(i, { ...sheet, columns: replace(sheet.columns, c, { ...column, title: e.target.value }) })} />
                <Choice label={`Value of column ${c + 1}`} options={values} value={column.value} onChange={(value) => setSheet(i, { ...sheet, columns: replace(sheet.columns, c, { ...column, value }) })} />
                <button type="button" className="plain" aria-label={`Remove column ${c + 1}`} onClick={() => setSheet(i, { ...sheet, columns: replace(sheet.columns, c) })}>
                  Remove
                </button>
              </div>
            ))}
          </div>
          <div className="tools">
            <button type="button" className="secondary" onClick={() => setSheet(i, { ...sheet, columns: [...sheet.columns, { title: 'New column', value: 'text' }] })}>
              Add a column
            </button>
            <button type="button" className="plain" onClick={() => setSheet(i)}>
              Remove this sheet
            </button>
          </div>
        </section>
      ))}
      <div className="tools">
        <button disabled={busy}>Save as draft</button>
        <button type="button" className="secondary" onClick={() => change({ sheets: [...pack.sheets, { title: 'New sheet', book: 'sales', by: 'line', columns: [{ title: 'Date', value: 'date' }, { title: 'Amount', value: 'gross' }] }] })}>
          Add a sheet
        </button>
        <button type="button" className="plain" onClick={onCancel}>
          Back
        </button>
      </div>
      <ErrorBox error={error} />
    </form>
  )
}
