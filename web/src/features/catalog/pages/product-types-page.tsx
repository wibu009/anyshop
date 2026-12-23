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
      return createDraft(`${editing ? 'Change' : 'Add'} the product type ${item.name}`, [
        { section, key, value: item as unknown as Item },
      ])
    })

  return (
    <>
      <h1>Product types</h1>
      <p className="muted">
        A type describes a kind of product, such as “Book”: the attributes its products have, the options that make variants, and how stock is counted. Every change starts as a
        draft: you see a preview, approve it, and only then it is used in the shop.
      </p>
      <ErrorBox error={types.error ?? configuration.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>Attributes</th>
              <th>Options</th>
              <th>Counted by</th>
              <th className="number">Tax</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {types.data?.map((type) => (
              <tr key={type.id}>
                <td>
                  {type.name}
                  {type.isArchived && <div className="muted">Archived: no new products</div>}
                </td>
                <td>
                  {type.attributes
                    .filter((a) => !a.isArchived)
                    .map((a) => `${a.name} (${kindNames[a.kind].toLowerCase()}${a.required ? ', required' : ''})`)
                    .join('; ') || '—'}
                </td>
                <td>
                  {type.options
                    .filter((o) => !o.isArchived)
                    .map((o) => o.name)
                    .join(', ') || '—'}
                </td>
                <td>{type.trackingMode === 'Serial' ? 'Serial number' : 'Pieces'}</td>
                <td className="number">{formatNumber(type.taxRate)}%</td>
                <td>
                  {published[type.key] && (
                    <>
                      <button
                        type="button"
                        className="secondary"
                        aria-label={`Edit ${type.name}`}
                        onClick={() => setEditing(type)}
                      >
                        Edit
                      </button>{' '}
                      <button
                        type="button"
                        className="secondary"
                        aria-label={`Archive ${type.name}`}
                        disabled={busy}
                        onClick={() =>
                          void run(() =>
                            createDraft(`Archive the product type ${type.name}`, [{ section, key: type.key, value: null }]),
                          )
                        }
                      >
                        Archive
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <h2>{editing ? `Edit ${editing.name}` : 'New product type'}</h2>
      {configuration.data && types.data && (
        <ProductTypeForm
          key={editing?.key ?? ''}
          initial={editing && readProductType(published[editing.key] ?? {})}
          retiredKeys={[...(editing?.attributes ?? []), ...(editing?.options ?? [])].filter((x) => x.isArchived).map((x) => x.key)}
          busy={busy}
          submitLabel="Save as draft"
          onSubmit={(item) => void save(item)}
        />
      )}
      {editing && (
        <p>
          <button type="button" className="secondary" onClick={() => setEditing(undefined)}>
            Cancel editing
          </button>
        </p>
      )}
      <ErrorBox error={error} />
    </>
  )
}
