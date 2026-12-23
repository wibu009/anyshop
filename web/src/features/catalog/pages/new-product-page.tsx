import { useState } from 'react'
import { AttributeFields, type Values } from '../attribute-fields'
import { OptionFields } from '../option-fields'
import type { Product, ProductType } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'

export function NewProductPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const { busy, error, run } = useAction()
  const [typeId, setTypeId] = useState('')
  const [name, setName] = useState('')
  const [sku, setSku] = useState('')
  const [price, setPrice] = useState('')
  const [barcode, setBarcode] = useState('')
  const [values, setValues] = useState<Values>({})
  const [options, setOptions] = useState<Record<string, string>>({})
  const [saved, setSaved] = useState<Product>()
  const offered = types.data?.filter((t) => !t.isArchived)
  const type = offered?.find((t) => t.id === typeId)

  const save = () =>
    run(async () => {
      setSaved(undefined)
      const chosen = Object.entries(options).map(([key, text]) => [key, splitValues(text)] as const)
      const product = await api.post<Product>('/products', {
        productTypeId: typeId,
        name,
        sku,
        barcode,
        price,
        attributes: values,
        options: Object.fromEntries(chosen.filter(([, list]) => list.length > 0)),
      })
      setSaved(product)
      setName('')
      setSku('')
      setBarcode('')
      setOptions({})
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
              setOptions({})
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
            <OptionFields
              options={type.options.filter((o) => !o.isArchived)}
              values={options}
              onChange={setOptions}
              errorOf={(key) => fieldError(error, `options.${key}`)}
            />
            <Field label="SKU" error={fieldError(error, 'sku')}>
              <input value={sku} onChange={(e) => setSku(e.target.value)} required maxLength={64} />
            </Field>
            {Object.values(options).every((text) => splitValues(text).length < 2) && (
              <Field label="Barcode (optional)" error={fieldError(error, 'barcode')}>
                <input value={barcode} onChange={(e) => setBarcode(e.target.value)} maxLength={64} />
              </Field>
            )}
            <Field label="Selling price" error={fieldError(error, 'price')}>
              <MoneyInput value={price} onChange={setPrice} required />
            </Field>
            <button disabled={busy}>Create product</button>
          </>
        )}
        <ErrorBox error={error} />
      </form>
      {saved && (
        <div className="success" role="status">
          Created “{saved.name}”
          {saved.variants.length > 1 && ` with ${saved.variants.length} variants`}. <a href={`#/products/${saved.id}`}>See it</a> or{' '}
          <a href="#/receive">receive stock</a>
        </div>
      )}
    </>
  )
}
