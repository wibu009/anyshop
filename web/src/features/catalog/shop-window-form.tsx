import { useState } from 'react'
import { CategorySelect } from './category-select'
import type { Product } from './types'
import { PicturePicker } from '../design/picture-picker'
import { pictureUrl } from '../design/pictures'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { readQuantity, writeQuantity } from '../../shared/lib/units'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

/** What customers of the web shop see of a product. */
export function ShopWindowForm({ product, isIngredient, canWait, onSaved }: { product: Product; isIngredient?: boolean; /** It can be ordered before it is there. */ canWait?: boolean; onSaved: () => Promise<void> }) {
  const [name, setName] = useState(product.name)
  const [description, setDescription] = useState(product.description)
  const [isOnline, setIsOnline] = useState(product.isOnline)
  const [categoryId, setCategoryId] = useState(product.categoryId ?? '')
  const [imageIds, setImageIds] = useState(product.imageIds)
  const [isEarly, setIsEarly] = useState(product.preorderMost !== null)
  const [most, setMost] = useState(writeQuantity(product.preorderMost ?? ''))
  const [expectedOn, setExpectedOn] = useState(product.expectedOn ?? '')
  const [isChoosing, setIsChoosing] = useState(false)
  const [isSaved, setIsSaved] = useState(false)
  const { busy, error, run } = useAction()
  const toFront = (id: string) => setImageIds((all) => [id, ...all.filter((x) => x !== id)])
  return (
    <form
      className="card wide"
      onChange={() => setIsSaved(false)}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put<Product>(`/products/${product.id}`, { name, description, isOnline, imageIds, ...(categoryId && { categoryId }), ...(canWait && isEarly && { preorderMost: readQuantity(most), expectedOn }) })
          setIsSaved(true)
          await onSaved()
        })
      }}
    >
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
      </Field>
      <Field label={t('Description')} error={fieldError(error, 'description')}>
        <textarea value={description} onChange={(e) => setDescription(e.target.value)} rows={6} maxLength={5000} />
        <small className="muted">{t('Empty lines make paragraphs, lines that start with - make a list, and **stars** make bold text.')}</small>
      </Field>
      <CategorySelect value={categoryId} onChange={setCategoryId} error={fieldError(error, 'categoryId')} />
      <h3>{t('Pictures')}</h3>
      <div className="picture-row">
        {imageIds.map((id, i) => (
          <figure key={id}>
            <img src={pictureUrl(id)} alt={t('Picture {i}', { i: i + 1 })} />
            <button type="button" className="plain" disabled={i === 0} onClick={() => toFront(id)} aria-label={t('Make picture {i} the main one', { i: i + 1 })}>
              {i === 0 ? t('Main') : t('To the front')}
            </button>
            <button type="button" className="plain" onClick={() => setImageIds((all) => all.filter((x) => x !== id))} aria-label={t('Remove picture {i}', { i: i + 1 })}>
              {t('Remove')}
            </button>
          </figure>
        ))}
        <button type="button" className="secondary" onClick={() => setIsChoosing(true)}>
          {t('Add a picture')}
        </button>
      </div>
      {!isIngredient && <p>
        <label>
          <input type="checkbox" checked={isOnline} onChange={(e) => setIsOnline(e.target.checked)} />{' '}{t('Show it in the web shop')}
        </label>{' '}
        {product.isOnline && product.slug && <a href={`/product/${product.slug}`}>{t('Look at it')}</a>}
      </p>}
      {canWait && (
        <>
          <p>
            <label>
              <input type="checkbox" checked={isEarly} onChange={(e) => setIsEarly(e.target.checked)} />{' '}{t('Customers can order it before the goods are there')}
            </label>
          </p>
          {isEarly && (
            <div className="row">
              <Field label={t('How many can wait, of each variant')} error={fieldError(error, 'preorderMost')}>
                <input value={most} onChange={(e) => setMost(e.target.value)} inputMode="decimal" required />
              </Field>
              <Field label={t('The goods should come on')} error={fieldError(error, 'expectedOn')}>
                <input type="date" value={expectedOn} onChange={(e) => setExpectedOn(e.target.value)} required />
              </Field>
            </div>
          )}
        </>
      )}
      <button disabled={busy}>{t('Save product')}</button>
      <ErrorBox error={error} />
      {isSaved && (
        <p className="success" role="status">
          {t('Saved.')}
        </p>
      )}
      {isChoosing && (
        <PicturePicker
          onClose={() => setIsChoosing(false)}
          onChoose={(media) => {
            setImageIds((all) => [...all.filter((x) => x !== media.id), media.id])
            setIsSaved(false)
            setIsChoosing(false)
          }}
        />
      )}
    </form>
  )
}
