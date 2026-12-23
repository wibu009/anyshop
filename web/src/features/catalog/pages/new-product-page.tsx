import { useState } from 'react'
import type { AttributeDefinition, Product, ProductType } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

type Values = Record<string, string | boolean>

/** One input per attribute of the chosen product type. */
function AttributeInput(props: {
  definition: AttributeDefinition
  value: string | boolean | undefined
  onChange: (value: string | boolean) => void
}) {
  const { definition, value, onChange } = props
  const text = typeof value === 'string' ? value : ''
  switch (definition.kind) {
    case 'YesNo':
      return (
        <select
          value={value === undefined || value === '' ? '' : String(value)}
          onChange={(e) => onChange(e.target.value === '' ? '' : e.target.value === 'true')}
          required={definition.required}
        >
          <option value="">Choose…</option>
          <option value="true">Yes</option>
          <option value="false">No</option>
        </select>
      )
    case 'Choice':
      return (
        <select value={text} onChange={(e) => onChange(e.target.value)} required={definition.required}>
          <option value="">Choose…</option>
          {definition.choices.map((choice) => (
            <option key={choice}>{choice}</option>
          ))}
        </select>
      )
    default:
      return (
        <input
          value={text}
          onChange={(e) => onChange(e.target.value)}
          required={definition.required}
          inputMode={definition.kind === 'Number' ? 'decimal' : undefined}
          maxLength={500}
        />
      )
  }
}

export function NewProductPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const { busy, error, run } = useAction()
  const [typeId, setTypeId] = useState('')
  const [name, setName] = useState('')
  const [sku, setSku] = useState('')
  const [price, setPrice] = useState('')
  const [values, setValues] = useState<Values>({})
  const [saved, setSaved] = useState('')
  const type = types.data?.find((t) => t.id === typeId)

  const save = () =>
    run(async () => {
      setSaved('')
      const product = await api.post<Product>('/products', { productTypeId: typeId, name, sku, price, attributes: values })
      setSaved(product.name)
      setName('')
      setSku('')
      setPrice('')
      setValues({})
    })

  return (
    <>
      <h1>New product</h1>
      <ErrorBox error={types.error} />
      {types.data?.length === 0 && (
        <p>
          Create a <a href="#/product-types">product type</a> first.
        </p>
      )}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void save()
        }}
      >
        <Field label="Product type" error={fieldError(error, 'productTypeId')}>
          <select
            value={typeId}
            onChange={(e) => {
              setTypeId(e.target.value)
              setValues({})
            }}
            required
          >
            <option value="">Choose…</option>
            {types.data?.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </Field>
        {type && (
          <>
            <Field label="Name" error={fieldError(error, 'name')}>
              <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
            </Field>
            {type.attributes.map((a) => (
              <Field
                key={a.key}
                label={a.required ? a.name : `${a.name} (optional)`}
                error={fieldError(error, `attributes.${a.key}`)}
              >
                <AttributeInput
                  definition={a}
                  value={values[a.key]}
                  onChange={(value) => setValues((all) => ({ ...all, [a.key]: value }))}
                />
              </Field>
            ))}
            <Field label="SKU" error={fieldError(error, 'sku')}>
              <input value={sku} onChange={(e) => setSku(e.target.value)} required maxLength={64} />
            </Field>
            <Field label="Selling price" error={fieldError(error, 'price')}>
              <input value={price} onChange={(e) => setPrice(e.target.value)} required inputMode="decimal" />
            </Field>
            <button disabled={busy}>Create product</button>
          </>
        )}
        <ErrorBox error={error} />
      </form>
      {saved && (
        <div className="success" role="status">
          Created “{saved}”. <a href="#/receive">Receive stock</a>
        </div>
      )}
    </>
  )
}
