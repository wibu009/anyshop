import { useState, type ReactNode } from 'react'
import type { AttributeKind, ProductTypeItem } from './types'
import { toKey } from '../../shared/lib/key'
import { splitValues } from '../../shared/lib/lines'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export const kindNames: Record<AttributeKind, string> = {
  Text: t('Text'),
  Number: t('Number'),
  YesNo: t('Yes or no'),
  Choice: t('Choice'),
}

interface Row {
  id: number
  /** Empty for a new attribute. */
  key: string
  name: string
  kind: AttributeKind
  required: boolean
  choices: string
}

interface OptionRow {
  id: number
  /** Empty for a new option. */
  key: string
  name: string
  values: string
}

const nextId = (rows: { id: number }[]) => Math.max(-1, ...rows.map((row) => row.id)) + 1

/** Fills in the missing keys. A key that was used before would bring the old values back. */
function withKeys<T extends { key: string; name: string }>(rows: T[], retired: string[], fallback: string) {
  const taken = [...rows.map((row) => row.key).filter(Boolean), ...retired]
  return rows.map((row, index) => {
    const key = row.key || toKey(row.name, taken, `${fallback}-${index + 1}`)
    if (!row.key) taken.push(key)
    return { ...row, key }
  })
}

/** Edits a product type of the configuration. Existing attributes keep their key, so products keep their values. */
export function ProductTypeForm(props: {
  initial?: ProductTypeItem
  /** Keys of archived attributes and options. A new one must not bring them back by accident. */
  retiredKeys?: string[]
  busy: boolean
  submitLabel: string
  onSubmit: (item: ProductTypeItem) => void
  children?: ReactNode
}) {
  const { initial, retiredKeys = [], busy, submitLabel, onSubmit, children } = props
  const [name, setName] = useState(initial?.name ?? '')
  const [trackingMode, setTrackingMode] = useState(initial?.trackingMode ?? 'Quantity')
  const [taxRate, setTaxRate] = useState(String(initial?.taxRate ?? 0))
  const [options, setOptions] = useState<OptionRow[]>(
    () => initial?.options?.map((o, id) => ({ id, key: o.key, name: o.name, values: o.values?.join(', ') ?? '' })) ?? [],
  )
  const [rows, setRows] = useState<Row[]>(
    () =>
      initial?.attributes.map((a, id) => ({
        id,
        key: a.key,
        name: a.name,
        kind: a.kind,
        required: a.required ?? false,
        choices: a.choices?.join('\n') ?? '',
      })) ?? [],
  )

  const change = (id: number, patch: Partial<Row>) =>
    setRows((all) => all.map((row) => (row.id === id ? { ...row, ...patch } : row)))

  const changeOption = (id: number, patch: Partial<OptionRow>) =>
    setOptions((all) => all.map((row) => (row.id === id ? { ...row, ...patch } : row)))

  const submit = () =>
    onSubmit({
      name,
      trackingMode,
      taxRate: Number(taxRate),
      attributes: withKeys(rows, retiredKeys, 'attribute').map((row) => {
        const choices = row.kind === 'Choice' ? row.choices.split('\n').filter((c) => c.trim()) : undefined
        return { key: row.key, name: row.name, kind: row.kind, required: row.required, ...(choices && { choices }) }
      }),
      options: withKeys(options, retiredKeys, 'option').map((row) => ({
        key: row.key,
        name: row.name,
        values: splitValues(row.values),
      })),
    })

  return (
    <form
      className="card wide"
      onSubmit={(e) => {
        e.preventDefault()
        submit()
      }}
    >
      <Field label={t('Type name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
      </Field>
      <Field label={t('Stock is counted by')}>
        <select value={trackingMode} onChange={(e) => setTrackingMode(e.target.value)}>
          <option value="Quantity">{t('Number of pieces')}</option>
          <option value="Serial">{t('Serial number of every piece, such as phones')}</option>
          <option value="None">{t('Nothing: it is made when somebody orders it, such as a coffee')}</option>
        </select>
      </Field>
      <Field label={t('Tax rate in percent')}>
        <input type="number" value={taxRate} min={0} max={100} step={0.01} onChange={(e) => setTaxRate(e.target.value)} required />
      </Field>
      <h3>{t('Attributes: what describes a product')}</h3>
      {rows.map((row) => (
        <div className="row" key={row.id}>
          <Field label={t('Attribute name')}>
            <input value={row.name} onChange={(e) => change(row.id, { name: e.target.value })} required maxLength={100} />
          </Field>
          <Field label={t('Kind')}>
            <select value={row.kind} onChange={(e) => change(row.id, { kind: e.target.value as AttributeKind })}>
              {Object.entries(kindNames).map(([kind, label]) => (
                <option key={kind} value={kind}>
                  {label}
                </option>
              ))}
            </select>
          </Field>
          {row.kind === 'Choice' && (
            <Field label={t('Choices, one per line')}>
              <textarea value={row.choices} rows={3} onChange={(e) => change(row.id, { choices: e.target.value })} required />
            </Field>
          )}
          <label>
            <input
              type="checkbox"
              checked={row.required}
              onChange={(e) => change(row.id, { required: e.target.checked })}
            />{' '}{t('Required')}
          </label>
          <button type="button" className="secondary" onClick={() => setRows((all) => all.filter((x) => x.id !== row.id))}>
            {t('Remove')}
          </button>
        </div>
      ))}
      <p>
        <button
          type="button"
          className="secondary"
          onClick={() =>
            setRows((all) => [
              ...all,
              { id: nextId(all), key: '', name: '', kind: 'Text', required: false, choices: '' },
            ])
          }
        >
          {t('Add attribute')}
        </button>
      </p>
      <h3>{t('Options: what makes variants, such as size and color')}</h3>
      {options.map((row) => (
        <div className="row" key={row.id}>
          <Field label={t('Option name')}>
            <input value={row.name} onChange={(e) => changeOption(row.id, { name: e.target.value })} required maxLength={100} />
          </Field>
          <Field label={t('Suggested values, separated by commas')}>
            <input value={row.values} onChange={(e) => changeOption(row.id, { values: e.target.value })} />
          </Field>
          <button type="button" className="secondary" onClick={() => setOptions((all) => all.filter((x) => x.id !== row.id))}>
            {t('Remove')}
          </button>
        </div>
      ))}
      {options.length < 3 && (
        <p>
          <button
            type="button"
            className="secondary"
            onClick={() => setOptions((all) => [...all, { id: nextId(all), key: '', name: '', values: '' }])}
          >
            {t('Add option')}
          </button>
        </p>
      )}
      {children}
      <button disabled={busy}>{submitLabel}</button>
    </form>
  )
}
