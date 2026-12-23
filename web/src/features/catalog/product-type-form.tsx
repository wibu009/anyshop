import { useState, type ReactNode } from 'react'
import type { AttributeKind, ProductTypeItem } from './types'
import { toKey } from '../../shared/lib/key'
import { Field } from '../../shared/ui/field'

export const kindNames: Record<AttributeKind, string> = {
  Text: 'Text',
  Number: 'Number',
  YesNo: 'Yes or no',
  Choice: 'Choice',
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

/** Edits a product type of the configuration. Existing attributes keep their key, so products keep their values. */
export function ProductTypeForm(props: {
  initial?: ProductTypeItem
  /** Keys of archived attributes. A new attribute must not bring one back by accident. */
  retiredKeys?: string[]
  busy: boolean
  submitLabel: string
  onSubmit: (item: ProductTypeItem) => void
  children?: ReactNode
}) {
  const { initial, retiredKeys = [], busy, submitLabel, onSubmit, children } = props
  const [name, setName] = useState(initial?.name ?? '')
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

  const submit = () => {
    const keys = [...rows.map((row) => row.key).filter(Boolean), ...retiredKeys]
    onSubmit({
      ...initial,
      name,
      attributes: rows.map((row, index) => {
        const key = row.key || toKey(row.name, keys, `attribute-${index + 1}`)
        if (!row.key) keys.push(key)
        const choices = row.kind === 'Choice' ? row.choices.split('\n').filter((c) => c.trim()) : undefined
        return { key, name: row.name, kind: row.kind, required: row.required, ...(choices && { choices }) }
      }),
    })
  }

  return (
    <form
      className="card wide"
      onSubmit={(e) => {
        e.preventDefault()
        submit()
      }}
    >
      <Field label="Type name">
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
      </Field>
      {rows.map((row) => (
        <div className="row" key={row.id}>
          <Field label="Attribute name">
            <input value={row.name} onChange={(e) => change(row.id, { name: e.target.value })} required maxLength={100} />
          </Field>
          <Field label="Kind">
            <select value={row.kind} onChange={(e) => change(row.id, { kind: e.target.value as AttributeKind })}>
              {Object.entries(kindNames).map(([kind, label]) => (
                <option key={kind} value={kind}>
                  {label}
                </option>
              ))}
            </select>
          </Field>
          {row.kind === 'Choice' && (
            <Field label="Choices, one per line">
              <textarea value={row.choices} rows={3} onChange={(e) => change(row.id, { choices: e.target.value })} required />
            </Field>
          )}
          <label>
            <input
              type="checkbox"
              checked={row.required}
              onChange={(e) => change(row.id, { required: e.target.checked })}
            />{' '}
            Required
          </label>
          <button type="button" className="secondary" onClick={() => setRows((all) => all.filter((x) => x.id !== row.id))}>
            Remove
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
              { id: Math.max(-1, ...all.map((x) => x.id)) + 1, key: '', name: '', kind: 'Text', required: false, choices: '' },
            ])
          }
        >
          Add attribute
        </button>
      </p>
      {children}
      <button disabled={busy}>{submitLabel}</button>
    </form>
  )
}
