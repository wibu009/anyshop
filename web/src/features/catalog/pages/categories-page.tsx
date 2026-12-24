import { useState } from 'react'
import { useCategories } from '../category-select'
import type { Category } from '../types'
import { useCatalog } from '../use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

function CategoryForm({ initial, categories, onSaved }: { initial?: Category; categories: Category[]; onSaved: () => Promise<void> }) {
  const [id, setId] = useState(() => initial?.id ?? crypto.randomUUID())
  const [name, setName] = useState(initial?.name ?? '')
  const [parentId, setParentId] = useState(initial?.parentId ?? '')
  const [position, setPosition] = useState(String(initial?.position ?? categories.length))
  const { busy, error, run } = useAction()
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put(`/categories/${id}`, { name, position: Number(position) || 0, ...(parentId && { parentId }) })
          if (!initial) {
            setId(crypto.randomUUID())
            setName('')
            setPosition(String(categories.length + 1))
          }
          await onSaved()
        })
      }}
    >
      <h2>{initial ? t('Change {name}', { name: initial.name }) : t('New category')}</h2>
      <Field label={t('Name')} error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={80} />
      </Field>
      <Field label={t('Inside of (optional)')} error={fieldError(error, 'parentId')}>
        <select value={parentId} onChange={(e) => setParentId(e.target.value)}>
          <option value="">{t('None')}</option>
          {categories
            .filter((c) => c.parentId === null && c.id !== initial?.id)
            .map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
        </select>
      </Field>
      <Field label={t('Place in the list, the smallest number first')}>
        <input type="number" value={position} onChange={(e) => setPosition(e.target.value)} min={0} max={9999} required />
      </Field>
      <button disabled={busy}>{initial ? t('Save the category') : t('Add the category')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** Shelves for finding products, in the shop and in the web shop. */
export function CategoriesPage() {
  const categories = useCategories()
  const { products, reload } = useCatalog()
  const [editing, setEditing] = useState<Category>()
  const { busy, error, run } = useAction()
  const count = (id: string) => products?.filter((p) => p.categoryId === id).length ?? 0
  return (
    <>
      <h1>{t('Categories')}</h1>
      <p className="muted">{t('They help people to find products. Attributes, taxes and serial numbers belong to the product type.')}</p>
      <ErrorBox error={categories.error ?? error} />
      {categories.data?.length === 0 && <p>{t('There are no categories yet. A small shop does not need any.')}</p>}
      {categories.data && categories.data.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Name')}</th>
                <th className="number">{t('Products')}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {categories.data.map((c) => (
                <tr key={c.id}>
                  <td style={{ paddingInlineStart: c.parentId ? '2.5rem' : undefined }}>{c.name}</td>
                  <td className="number">{count(c.id)}</td>
                  <td>
                    <button type="button" className="secondary" aria-label={t('Edit {name}', { name: c.path })} onClick={() => setEditing(c)}>
                      {t('Edit')}
                    </button>{' '}
                    <button
                      type="button"
                      className="secondary"
                      disabled={busy}
                      aria-label={t('Remove {name}', { name: c.path })}
                      onClick={() =>
                        confirm(t('Remove {name}? Its products stay, and are in no category then.', { name: c.path })) &&
                        void run(async () => {
                          await api.post(`/categories/${c.id}/remove`)
                          setEditing(undefined)
                          await Promise.all([categories.reload(), reload()])
                        })
                      }
                    >
                      {t('Remove')}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {categories.data && (
        <CategoryForm
          key={editing?.id ?? ''}
          initial={editing}
          categories={categories.data}
          onSaved={async () => {
            setEditing(undefined)
            await categories.reload()
          }}
        />
      )}
    </>
  )
}
