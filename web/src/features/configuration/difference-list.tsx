import { useState } from 'react'
import { AttributeFields, type Values } from '../catalog/attribute-fields'
import { kindNames } from '../catalog/product-type-form'
import type { AttributeDefinition, ProductTypeItem } from '../catalog/types'
import type { Difference, Item, Problem } from './types'

const kindLabels = { Added: 'New', Changed: 'Changed', Removed: 'Removed' }
const sectionLabels: Record<string, string> = { productTypes: 'Product type', features: 'Feature' }

/** The form people will get when they add a product of this type. */
function ProductTypePreview({ item }: { item: ProductTypeItem }) {
  const [values, setValues] = useState<Values>({})
  const attributes = item.attributes.map(
    (a): AttributeDefinition => ({ ...a, required: a.required ?? false, choices: a.choices ?? [], isArchived: false }),
  )
  return (
    <fieldset className="preview">
      <legend>Preview of the “New product” form for {item.name}</legend>
      {attributes.length > 0 ? (
        <AttributeFields attributes={attributes} values={values} onChange={setValues} />
      ) : (
        <p className="muted">Only a name, SKU and price.</p>
      )}
    </fieldset>
  )
}

function describe(section: string, item: Item | null): string[] {
  if (!item) return ['—']
  if (section === 'features') return [item.enabled === true ? 'On' : 'Off']
  if (section === 'productTypes' && Array.isArray(item.attributes)) {
    const type = item as unknown as ProductTypeItem
    return [
      `Name: ${type.name}`,
      ...type.attributes.map(
        (a) =>
          `${a.name}: ${(kindNames[a.kind] ?? a.kind).toLowerCase()}${a.required ? ', required' : ''}${a.choices?.length ? `, choices ${a.choices.join(' / ')}` : ''}`,
      ),
    ]
  }
  return [JSON.stringify(item)]
}

/** Shows every changed item before and after. The exact values are always one click away. */
export function DifferenceList(props: { differences: Difference[]; problems?: Problem[]; preview?: boolean }) {
  const { differences, problems = [], preview = false } = props
  if (differences.length === 0) return <p>Nothing changes.</p>
  return differences.map((d) => {
    const own = problems.filter((p) => p.section === d.section && p.key === d.key)
    const type = d.after as unknown as ProductTypeItem | null
    return (
      <section className="card wide difference" key={`${d.section}/${d.key}`}>
        <h3>
          {kindLabels[d.kind]}: {sectionLabels[d.section] ?? d.section} <code>{d.key}</code>
        </h3>
        {d.kind === 'Removed' && d.section === 'productTypes' && (
          <p>The type is archived. Its products can still be sold, but no new ones can be added.</p>
        )}
        <div className="columns">
          <div>
            <h4>Now</h4>
            <ul>
              {describe(d.section, d.before).map((line) => (
                <li key={line}>{line}</li>
              ))}
            </ul>
          </div>
          <div>
            <h4>After</h4>
            <ul>
              {describe(d.section, d.after).map((line) => (
                <li key={line}>{line}</li>
              ))}
            </ul>
          </div>
        </div>
        {preview && own.length === 0 && d.section === 'productTypes' && type && <ProductTypePreview item={type} />}
        <details>
          <summary>Exact values</summary>
          <pre>{JSON.stringify({ now: d.before, after: d.after }, null, 2)}</pre>
        </details>
      </section>
    )
  })
}

export function ProblemList({ problems }: { problems: Problem[] }) {
  if (problems.length === 0) return null
  return (
    <div className="error" role="alert">
      <strong>Fix this first:</strong>
      <ul>
        {problems.map((p) => (
          <li key={`${p.section}/${p.key}/${p.field}/${p.message}`}>{p.message}</li>
        ))}
      </ul>
    </div>
  )
}
