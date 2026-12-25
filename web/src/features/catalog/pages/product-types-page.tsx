import { useState } from 'react'
import { createDraft } from '../../configuration/create-draft'
import type { Configuration, Item } from '../../configuration/types'
import { kindNames, ProductTypeForm } from '../product-type-form'
import { readProductType } from '../read-product-type'
import type { ProductType, ProductTypeItem } from '../types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber } from '../../../shared/lib/format'
import { toKey } from '../../../shared/lib/key'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

const section = 'productTypes'

export function ProductTypesPage() {
  const types = useLoad<ProductType[]>('/product-types')
  const configuration = useLoad<Configuration>('/configuration')
  const { busy, error, run } = useAction()
  const [editing, setEditing] = useState<ProductType>()
  const published = configuration.data?.sections[section] ?? {}

  const save = (item: ProductTypeItem) =>
    run(() => {
      const key = editing?.key ?? toKey(item.name, types.data?.map((t) => t.key) ?? [], 'type')
      return createDraft(t('{part} the product type {name}', { part: editing ? t('Change') : t('Add'), name: item.name }), [
        { section, key, value: item as unknown as Item },
      ])
    })

  return (
    <>
      <h1>{t('Product types')}</h1>
      <p className="muted">
        {t('A type describes a kind of product, such as “Book”: the attributes its products have, the options that make variants, and how stock is counted. Every change starts as a draft: you see a preview, approve it, and only then it is used in the shop.')}
      </p>
      <ErrorBox error={types.error ?? configuration.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Name')}</th>
              <th>{t('Attributes')}</th>
              <th>{t('Options')}</th>
              <th>{t('Counted by')}</th>
              <th className="number">{t('Tax')}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {types.data?.map((type) => (
              <tr key={type.id}>
                <td>
                  {type.name}
                  {type.isArchived && <div className="muted">{t('Archived: no new products')}</div>}
                </td>
                <td>
                  {type.attributes
                    .filter((a) => !a.isArchived)
                    .map((a) => `${a.name} (${kindNames[a.kind].toLowerCase()}${a.required ? `, ${t('required')}` : ''})`)
                    .join('; ') || '—'}
                </td>
                <td>
                  {type.options
                    .filter((o) => !o.isArchived)
                    .map((o) => o.name)
                    .join(', ') || '—'}
                </td>
                <td>{type.trackingMode === 'Serial' ? t('Serial number') : type.trackingMode === 'None' ? t('Made to order') : type.trackingMode === 'Bundle' ? t('Its parts') : type.trackingMode === 'Batch' ? t('Batches with expiry dates') : t('Pieces')}</td>
                <td className="number">{formatNumber(type.taxRate)}%</td>
                <td>
                  {published[type.key] && (
                    <>
                      <button
                        type="button"
                        className="secondary"
                        aria-label={t('Edit {name}', { name: type.name })}
                        onClick={() => setEditing(type)}
                      >
                        {t('Edit')}
                      </button>{' '}
                      <button
                        type="button"
                        className="secondary"
                        aria-label={t('Archive {name}', { name: type.name })}
                        disabled={busy}
                        onClick={() =>
                          void run(() =>
                            createDraft(t('Archive the product type {name}', { name: type.name }), [{ section, key: type.key, value: null }]),
                          )
                        }
                      >
                        {t('Archive')}
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <h2>{editing ? t('Edit {name}', { name: editing.name }) : t('New product type')}</h2>
      {configuration.data && types.data && (
        <ProductTypeForm
          key={editing?.key ?? ''}
          initial={editing && readProductType(published[editing.key] ?? {})}
          retiredKeys={[...(editing?.attributes ?? []), ...(editing?.options ?? [])].filter((x) => x.isArchived).map((x) => x.key)}
          busy={busy}
          submitLabel={t('Save as draft')}
          onSubmit={(item) => void save(item)}
        />
      )}
      {editing && (
        <p>
          <button type="button" className="secondary" onClick={() => setEditing(undefined)}>
            {t('Cancel editing')}
          </button>
        </p>
      )}
      <ErrorBox error={error} />
    </>
  )
}
