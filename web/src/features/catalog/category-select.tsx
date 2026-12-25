import type { Category } from './types'
import { useLoad } from '../../shared/hooks/use-load'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

/** The categories of the shop. Nothing if it has none, so small shops never see them. */
export const useCategories = () => useLoad<Category[]>('/categories')

/** Whether a product is in a category or in one inside of it. */
export const isIn = (categories: Category[], productCategoryId: string | null, chosen: string) =>
  chosen === '' || productCategoryId === chosen || categories.some((c) => c.id === productCategoryId && c.parentId === chosen)

export function CategorySelect({ value, onChange, label, error, none }: { value: string; onChange: (id: string) => void; label?: string; error?: string; none?: string }) {
  const categories = useCategories().data
  if (!categories || categories.length === 0) return null
  return (
    <Field label={label ?? t('Category')} error={error}>
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">{none ?? t('None')}</option>
        {categories.map((c) => (
          <option key={c.id} value={c.id}>
            {c.path}
          </option>
        ))}
      </select>
    </Field>
  )
}
