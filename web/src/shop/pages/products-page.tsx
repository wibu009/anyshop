import { ProductGrid } from '../components/product-grid'
import { navigate, useLocation } from '../router'
import { useShop } from '../shop-context'
import type { ProductList } from '../types'
import { useTitle } from '../use-title'
import { useLoad } from '../../shared/hooks/use-load'
import { t } from '../../shared/i18n/t'

const size = 24
const sorts = [
  ['Newest', t('Newest first')],
  ['Cheapest', t('Lowest price first')],
  ['Dearest', t('Highest price first')],
  ['Name', t('By name')],
]

export function ProductsPage() {
  const { front, kinds, categories } = useShop()
  const query = useLocation().searchParams
  const kind = kinds.find((k) => k.key === query.get('kind'))
  const category = categories.find((c) => c.slug === query.get('category'))
  // The open one, or the one that it is in.
  const shelf = category?.parent ?? category?.slug
  const inner = categories.filter((c) => c.parent !== null && c.parent === shelf)
  const search = query.get('search') ?? ''
  const filters = query.getAll('filter')
  const page = Math.max(1, Number(query.get('page')) || 1)
  const { data, error } = useLoad<ProductList>(`/web-shop/products?${query}&size=${size}`)
  const title = search ? t('Results for “{search}”', { search }) : (category?.name ?? kind?.name ?? t('All products'))
  useTitle(title)

  /** Everything about the list is in the address, so it can be shared and the back button works. */
  const change = (edit: (next: URLSearchParams) => void) => {
    const next = new URLSearchParams(query)
    next.delete('page')
    edit(next)
    navigate(`/products${next.size > 0 ? `?${next}` : ''}`, true)
  }
  const set = (name: string, value: string) => change((next) => (value ? next.set(name, value) : next.delete(name)))
  const toggle = (value: string) =>
    change((next) => {
      const rest = filters.filter((f) => f !== value)
      next.delete('filter')
      for (const f of rest.length < filters.length ? rest : [...filters, value]) next.append('filter', f)
    })
  const pages = Math.ceil((data?.total ?? 0) / size)
  const go = (to: number) => {
    const next = new URLSearchParams(query)
    next.set('page', String(to))
    navigate(`/products?${next}`)
  }

  return (
    <div className="inner products-page">
      <h1>{title}</h1>
      <div className="list-tools">
        {categories.length > 0 && (
          <div className="chips" role="group" aria-label={t('Category')}>
            {[{ slug: '', name: t('All') }, ...categories.filter((c) => c.parent === null)].map((c) => (
              <button key={c.slug} type="button" aria-pressed={(shelf ?? '') === c.slug} onClick={() => set('category', c.slug)}>
                {c.name}
              </button>
            ))}
          </div>
        )}
        {inner.length > 0 && (
          <div className="chips inner-shelves" role="group" aria-label={t('Part of the category')}>
            {inner.map((c) => (
              <button key={c.slug} type="button" aria-pressed={category?.slug === c.slug} onClick={() => set('category', category?.slug === c.slug ? shelf! : c.slug)}>
                {c.name}
              </button>
            ))}
          </div>
        )}
        {kinds.length > 1 && categories.length > 0 && (
          <label className="inline">
            <span className="hidden">{t('Kind of product')}</span>
            <select
              value={kind?.key ?? ''}
              onChange={(e) =>
                change((next) => {
                  next.delete('filter')
                  if (e.target.value) next.set('kind', e.target.value)
                  else next.delete('kind')
                })
              }
            >
              <option value="">{t('All kinds')}</option>
              {kinds.map((k) => (
                <option key={k.key} value={k.key}>
                  {k.name}
                </option>
              ))}
            </select>
          </label>
        )}
        {kinds.length > 1 && categories.length === 0 && (
          <div className="chips" role="group" aria-label={t('Kind of product')}>
            {[{ key: '', name: t('All') }, ...kinds].map((k) => (
              <button
                key={k.key}
                type="button"
                aria-pressed={(kind?.key ?? '') === k.key}
                onClick={() =>
                  change((next) => {
                    next.delete('filter')
                    if (k.key) next.set('kind', k.key)
                    else next.delete('kind')
                  })
                }
              >
                {k.name}
              </button>
            ))}
          </div>
        )}
        <label className="inline">
          <input type="checkbox" checked={query.get('inStock') === 'true'} onChange={(e) => set('inStock', e.target.checked ? 'true' : '')} />
          {t('In stock')}
        </label>
        {(front.hasSale || query.get('onSale') === 'true') && (
          <label className="inline">
            <input type="checkbox" checked={query.get('onSale') === 'true'} onChange={(e) => set('onSale', e.target.checked ? 'true' : '')} />
            {t('Cheaper now')}
          </label>
        )}
        <label className="inline">
          <span className="hidden">{t('Sort by')}</span>
          <select value={query.get('sort') ?? 'Newest'} onChange={(e) => set('sort', e.target.value === 'Newest' ? '' : e.target.value)}>
            {sorts.map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
      </div>
      {kind?.filters.map((filter) => (
        <fieldset className="filter" key={filter.key}>
          <legend>{filter.name}</legend>
          {filter.values.map((value) => {
            const facet = `${filter.key}=${value}`
            return (
              <button key={value} type="button" aria-pressed={filters.includes(facet)} onClick={() => toggle(facet)}>
                {value}
              </button>
            )
          })}
        </fieldset>
      ))}
      {error ? <p className="notice">{t('The products could not be loaded. Check your connection and try again.')}</p> : null}
      <p className="muted" role="status">
        {data && (data.total === 0 ? t('Nothing fits. Try fewer words or filters.') : `${data.total} ${data.total === 1 ? t('product') : t('products')}`)}
      </p>
      <ProductGrid products={data?.products ?? []} layout={page > 1 && front.theme.productList === 'editorial' ? 'grid' : String(front.theme.productList)} />
      {pages > 1 && (
        <nav className="pages" aria-label={t('Pages of the list')}>
          <button type="button" className="button second" disabled={page <= 1} onClick={() => go(page - 1)}>
            {t('Back')}
          </button>
          <span>
            {t('Page {page} of {pages}', { page, pages })}
          </span>
          <button type="button" className="button second" disabled={page >= pages} onClick={() => go(page + 1)}>
            {t('More')}
          </button>
        </nav>
      )}
    </div>
  )
}
