import { useState } from 'react'
import type { AttributeKind, ProductType } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

interface Draft {
  id: number
  name: string
  kind: AttributeKind
  required: boolean
  choices: string
}

const kinds: Record<AttributeKind, string> = { Text: 'Text', Number: 'Number', YesNo: 'Yes or no', Choice: 'Choice' }

export function ProductTypesPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const { busy, error, run } = useAction()
  const [name, setName] = useState('')
  const [attributes, setAttributes] = useState<Draft[]>([])
  const [saved, setSaved] = useState('')

  const change = (id: number, patch: Partial<Draft>) =>
    setAttributes((all) => all.map((a) => (a.id === id ? { ...a, ...patch } : a)))

  const save = () =>
    run(async () => {
      setSaved('')
      const type = await api.post<ProductType>('/product-types', {
        name,
        attributes: attributes.map((a) => ({
          name: a.name,
          kind: a.kind,
          required: a.required,
          choices: a.kind === 'Choice' ? a.choices.split(',') : [],
        })),
      })
      setSaved(type.name)
      setName('')
      setAttributes([])
      await types.reload()
    })

  return (
    <>
      <h1>Product types</h1>
      <p className="muted">
        A type describes a kind of product, such as “Book”, and the attributes its products have. Stock is counted by
        quantity.
      </p>
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          void save()
        }}
      >
        <Field label="Type name" error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        {attributes.map((a, index) => (
          <div className="row" key={a.id}>
            <Field label="Attribute name" error={fieldError(error, `attributes.${index}`)}>
              <input value={a.name} onChange={(e) => change(a.id, { name: e.target.value })} required maxLength={100} />
            </Field>
            <Field label="Kind">
              <select value={a.kind} onChange={(e) => change(a.id, { kind: e.target.value as AttributeKind })}>
                {Object.entries(kinds).map(([kind, label]) => (
                  <option key={kind} value={kind}>
                    {label}
                  </option>
                ))}
              </select>
            </Field>
            {a.kind === 'Choice' && (
              <Field label="Choices, separated by commas">
                <input value={a.choices} onChange={(e) => change(a.id, { choices: e.target.value })} required />
              </Field>
            )}
            <label>
              <input
                type="checkbox"
                checked={a.required}
                onChange={(e) => change(a.id, { required: e.target.checked })}
              />{' '}
              Required
            </label>
            <button
              type="button"
              className="secondary"
              onClick={() => setAttributes((all) => all.filter((x) => x.id !== a.id))}
            >
              Remove
            </button>
          </div>
        ))}
        <p>
          <button
            type="button"
            className="secondary"
            onClick={() =>
              setAttributes((all) => [
                ...all,
                { id: Math.max(0, ...all.map((a) => a.id)) + 1, name: '', kind: 'Text', required: false, choices: '' },
              ])
            }
          >
            Add attribute
          </button>
        </p>
        <ErrorBox error={error} />
        <button disabled={busy}>Create product type</button>
      </form>
      {saved && (
        <div className="success" role="status">
          Created “{saved}”. <a href="#/new-product">Add a product</a>
        </div>
      )}

      <h2>Existing types</h2>
      <ErrorBox error={types.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>Attributes</th>
            </tr>
          </thead>
          <tbody>
            {types.data?.map((type) => (
              <tr key={type.id}>
                <td>{type.name}</td>
                <td>
                  {type.attributes
                    .map((a) => `${a.name} (${kinds[a.kind].toLowerCase()}${a.required ? ', required' : ''})`)
                    .join('; ') || '—'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
