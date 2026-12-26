import { useState } from 'react'
import { AttributeFields, type Values } from '../attribute-fields'
import { OptionFields } from '../option-fields'
import { CategorySelect } from '../category-select'
import type { Product, ProductType } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { t } from '../../../shared/i18n/t'

export function NewProductPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const { busy, error, run } = useAction()
  const [typeId, setTypeId] = useState('')
  const [name, setName] = useState('')
  const [sku, setSku] = useState('')
  const [price, setPrice] = useState('')
  const [barcode, setBarcode] = useState('')
  const [categoryId, setCategoryId] = useState('')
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
        ...(categoryId && { categoryId }),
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
      <h1>{t('New product')}</h1>
      <ErrorBox error={types.error} />
      {offered?.length === 0 && (
        <p>
          {t('Create a {link} first.', { link: <a href="#/product-types">{t('product type')}</a> })}
        </p>
      )}
      <p className="muted">{t('Many products at once? {link}', { link: <a href="#/import">{t('Bring them from a file')}</a> })}</p>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void save()
        }}
      >
        <Field label={t('Product type')} error={fieldError(error, 'productTypeId')}>
          <select
            value={typeId}
            onChange={(e) => {
              setTypeId(e.target.value)
              setValues({})
              setOptions({})
            }}
            required
          >
            <option value="">{t('Choose…')}</option>
            {offered?.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </Field>
        {type && (
          <>
            <Field label={t('Name')} error={fieldError(error, 'name')}>
              <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
            </Field>
            <CategorySelect label={t('Category (optional)')} value={categoryId} onChange={setCategoryId} error={fieldError(error, 'categoryId')} />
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
            <Field label={t('SKU')} error={fieldError(error, 'sku')}>
              <input value={sku} onChange={(e) => setSku(e.target.value)} required maxLength={64} />
            </Field>
            {Object.values(options).every((text) => splitValues(text).length < 2) && (
              <Field label={t('Barcode (optional)')} error={fieldError(error, 'barcode')}>
                <input value={barcode} onChange={(e) => setBarcode(e.target.value)} maxLength={64} />
              </Field>
            )}
            <Field label={t('Selling price')} error={fieldError(error, 'price')}>
              <MoneyInput value={price} onChange={setPrice} required />
            </Field>
            <button disabled={busy}>{t('Create product')}</button>
          </>
        )}
        <ErrorBox error={error} />
      </form>
      {saved && (
        <div className="success" role="status">
          {t('Created “{name}”{variants}. {link}', { name: saved.name, variants: saved.variants.length > 1 && ' ' + t('with {variants} variants', { variants: saved.variants.length }), link: <a href={`#/products/${saved.id}`}>{t('See it')}</a> })}
          {type?.trackingMode !== 'None' && type?.trackingMode !== 'Bundle' && <>{' '}{t('or')}{' '}<a href="#/receive">{t('receive stock')}</a></>}
        </div>
      )}
    </>
  )
}
