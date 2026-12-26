import { useState } from 'react'
import type { ProductType, Recipe } from './types'
import type { CatalogItem } from './use-catalog'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useLoad } from '../../shared/hooks/use-load'
import { extrasOf } from '../../shared/lib/extras'
import { formatMoney } from '../../shared/lib/format'
import { isDivided, readQuantity, signOf, writeQuantity } from '../../shared/lib/units'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

interface Row {
  id: number
  ingredientId: string
  amount: string
}

/** Of which variant or extra the form edits the recipe. */
type Target = { variantId: string } | { productTypeId: string; extraId: string }

function RecipeEditor({ name, target, saved, ingredients, others, isBundle, onSaved }: {
  /** The parts are goods that somebody packs, and not what a kitchen uses. */
  isBundle?: boolean
  name: string
  target: Target
  saved: Recipe['items']
  ingredients: CatalogItem[]
  /** The recipes of the other sizes, because they begin in the same way. */
  others: { name: string; items: Recipe['items'] }[]
  onSaved: () => Promise<void>
}) {
  const toRows = (items: Recipe['items']) => items.map((item, id): Row => ({ id, ingredientId: item.ingredientId, amount: writeQuantity(item.amount) }))
  const [rows, setRows] = useState(() => toRows(saved))
  const [isSaved, setIsSaved] = useState(false)
  const { busy, error, run } = useAction()
  const user = useUser()
  const unitOf = (row: Row) => ingredients.find((i) => i.id === row.ingredientId)?.unit
  const change = (next: Row[]) => {
    setIsSaved(false)
    setRows(next)
  }
  // Only to look at. The server calculates what counts.
  const cost = rows.reduce((sum, row) => sum + Number(ingredients.find((i) => i.id === row.ingredientId)?.averageCost ?? 0) * (Number(readQuantity(row.amount)) || 0), 0)
  const about = formatMoney(String(Math.round(cost * 100) / 100))
  return (
    <form
      className="card wide"
      aria-label={isBundle ? t('What is in {name}', { name }) : t('What {name} is made of', { name })}
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.put('/recipes', { ...target, items: rows.map(({ ingredientId, amount }) => ({ ingredientId, amount: readQuantity(amount) })) })
          setIsSaved(true)
          await onSaved()
        })
      }}
    >
      <h3>{name}</h3>
      {rows.length === 0 && <p className="muted">{isBundle ? t('Nothing yet, so nobody can buy it.') : t('Nothing is taken out of the stock for it.')}</p>}
      {rows.map((row, index) => (
        <div className="row" key={row.id}>
          <Field label={isBundle ? t('Product') : t('Ingredient')}>
            <select value={row.ingredientId} required onChange={(e) => change(rows.map((r) => (r === row ? { ...r, ingredientId: e.target.value } : r)))}>
              <option value="">{t('Choose…')}</option>
              {ingredients
                .filter((i) => i.id === row.ingredientId || (!i.isArchived && !rows.some((r) => r.ingredientId === i.id)))
                .map((i) => (
                  <option key={i.id} value={i.id}>
                    {i.name}
                  </option>
                ))}
            </select>
          </Field>
          <Field label={isDivided(unitOf(row)) ? t('Amount for one, in {unit}', { unit: signOf(unitOf(row)) }) : isBundle ? t('How many') : t('Amount for one')} error={fieldError(error, `items.${index}.amount`)}>
            <input inputMode="decimal" required value={row.amount} onChange={(e) => change(rows.map((r) => (r === row ? { ...r, amount: e.target.value } : r)))} />
          </Field>
          <button type="button" className="secondary" onClick={() => change(rows.filter((r) => r !== row))}>
            {t('Remove')}
          </button>
        </div>
      ))}
      {can(user, 'ViewCosts') && rows.length > 0 && <p className="muted">{isBundle ? t('The parts cost about {cost} now.', { cost: about }) : t('The ingredients cost about {cost} now.', { cost: about })}</p>}
      <p>
        <button type="button" className="secondary" onClick={() => change([...rows, { id: Math.max(-1, ...rows.map((r) => r.id)) + 1, ingredientId: '', amount: '' }])}>
          {isBundle ? t('Add a product') : t('Add an ingredient')}
        </button>{' '}
        {rows.length === 0 && others.map((other) => (
          <button key={other.name} type="button" className="secondary" onClick={() => change(toRows(other.items))}>
            {t('Begin like {name}', { name: other.name })}
          </button>
        ))}
      </p>
      <button disabled={busy}>{isBundle ? t('Save what is in it') : t('Save the recipe')}</button> {isSaved && <span role="status">{t('Saved.')}</span>}
      <ErrorBox error={error} />
    </form>
  )
}

/** What a drink takes out of the stock (rule 2.15). */
export function Recipes({ type, items, all }: { type: ProductType; items: CatalogItem[]; all: CatalogItem[] }) {
  const isBundle = type.trackingMode === 'Bundle'
  const recipes = useLoad<Recipe[]>(`/products/${items[0]!.product.id}/recipes`)
  const ingredients = all.filter((i) => i.hasStock && !i.hasSerials).sort((a, b) => Number(b.isIngredient) - Number(a.isIngredient) || a.name.localeCompare(b.name))
  const extras = extrasOf(type.extras, type.extras.flatMap((g) => g.items.map((i) => `${g.key}/${i.key}`)))
  if (!recipes.data) return <ErrorBox error={recipes.error} />
  const of = (test: (r: Recipe) => boolean) => recipes.data?.find(test)?.items ?? []
  const names = new Map(items.map((i) => [i.id, Object.values(i.options).join(', ') || i.product.name]))
  return (
    <>
      <h2>{isBundle ? t('What is in it') : t('What it is made of')}</h2>
      <p className="muted">{isBundle ? t('Every sale takes these goods out of the stock, and the bundle is sold out as soon as one of them is. A return brings them back.') : t('Every sale takes these ingredients out of the stock, and the reports know what a drink costs. Count the ingredients now and then, because nobody weighs every spoon.')}</p>
      {ingredients.length === 0 && <p className="warning">{t('There is nothing to choose yet. Add products such as milk first, with a product type that is only an ingredient.')}</p>}
      {items.filter((i) => !i.isArchived).map((item) => (
        <RecipeEditor
          key={item.id}
          name={names.get(item.id)!}
          target={{ variantId: item.id }}
          saved={of((r) => r.variantId === item.id)}
          ingredients={ingredients}
          others={recipes.data!.filter((r) => r.variantId && r.variantId !== item.id && names.has(r.variantId)).map((r) => ({ name: names.get(r.variantId!)!, items: r.items }))}
          isBundle={isBundle}
          onSaved={recipes.reload}
        />
      ))}
      {extras.length > 0 && (
        <details>
          <summary>{t('Extras, for every product of the type “{name}”', { name: type.name })}</summary>
          {extras.map((extra) => (
            <RecipeEditor key={extra.id} name={`${extra.group}: ${extra.name}`} target={{ productTypeId: type.id, extraId: extra.id }} saved={of((r) => r.extraId === extra.id)} ingredients={ingredients} others={[]} onSaved={recipes.reload} />
          ))}
        </details>
      )}
    </>
  )
}
