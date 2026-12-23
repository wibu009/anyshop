import { useState } from 'react'
import { AttributeFields, type Values } from '../attribute-fields'
import type { Product, ProductType } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

export function NewProductPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const { busy, error, run } = useAction()
  const [typeId, setTypeId] = useState('')
  const [name, setName] = useState('')
  const [sku, setSku] = useState('')
  const [price, setPrice] = useState('')
  const [values, setValues] = useState<Values>({})
  const [saved, setSaved] = useState('')
  const offered = types.data?.filter((t) => !t.isArchived)
  const type = offered?.find((t) => t.id === typeId)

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
      {offered?.length === 0 && (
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
            {offered?.map((t) => (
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
            <AttributeFields
              attributes={type.attributes.filter((a) => !a.isArchived)}
              values={values}
              onChange={setValues}
              errorOf={(key) => fieldError(error, `attributes.${key}`)}
            />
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
