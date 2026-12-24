import { useState } from 'react'
import { AttributeFields, type Values } from '../catalog/attribute-fields'
import { OptionFields } from '../catalog/option-fields'
import { readProductType } from '../catalog/read-product-type'
import type { AttributeDefinition, ProductTypeItem } from '../catalog/types'
import type { Difference, Problem } from './types'
import { t } from '../../shared/i18n/t'
import { say, sayLabels } from '../../shared/i18n/say'

const kindLabels = { Added: t('New'), Changed: t('Changed'), Removed: t('Removed') }

/** The form people will get when they add a product of this type. */
function ProductTypePreview({ item }: { item: ProductTypeItem }) {
  const [values, setValues] = useState<Values>({})
  const [options, setOptions] = useState<Record<string, string>>({})
  const attributes = item.attributes.map(
    (a): AttributeDefinition => ({ ...a, required: a.required ?? false, choices: a.choices ?? [], isArchived: false }),
  )
  return (
    <fieldset className="preview">
      <legend>{t('Preview of the “New product” form for {name}', { name: item.name })}</legend>
      <AttributeFields attributes={attributes} values={values} onChange={setValues} />
      <OptionFields options={item.options ?? []} values={options} onChange={setOptions} />
      {attributes.length + (item.options?.length ?? 0) === 0 && <p className="muted">{t('Only a name, SKU and price.')}</p>}
    </fieldset>
  )
}

/**
 * Shows every changed item before and after. The server writes the description from the same data that it
 * publishes; this page does not interpret the values itself.
 */
export function DifferenceList(props: { differences: Difference[]; problems?: Problem[]; preview?: boolean }) {
  const { differences, problems = [], preview = false } = props
  if (differences.length === 0) return <p>{t('Nothing changes.')}</p>
  return differences.map((d) => {
    const isBroken = problems.some((p) => p.section === d.section && p.key === d.key)
    return (
      <section className="card wide difference" key={`${d.section}/${d.key}`}>
        <h3>
          {kindLabels[d.kind]}: {say(d.title)}
        </h3>
        <p className="muted">
          {t('Key {code}', { code: <code>{d.key}</code> })}
        </p>
        {d.warnings.map((warning) => (
          <p className="warning" key={warning}>
            {say(warning)}
          </p>
        ))}
        {d.lines.length > 0 ? (
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th />
                  <th>{t('Now')}</th>
                  <th>{t('After')}</th>
                </tr>
              </thead>
              <tbody>
                {d.lines.map((line) => (
                  <tr key={line.label} className={line.before === line.after ? 'muted' : undefined}>
                    <td>{say(line.label)}</td>
                    <td>{sayLabels(line.before) ?? '—'}</td>
                    <td>{sayLabels(line.after) ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <p>{t('This item has mistakes, so it cannot be described. Look at the exact values.')}</p>
        )}
        {preview && !isBroken && d.section === 'productTypes' && d.after && (
          <ProductTypePreview item={readProductType(d.after)} />
        )}
        <details open={d.lines.length === 0}>
          <summary>{t('Exact values')}</summary>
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
      <strong>{t('Fix this first:')}</strong>
      <ul>
        {problems.map((p) => (
          <li key={`${p.section}/${p.key}/${p.field}/${p.message}`}>{say(p.message)}</li>
        ))}
      </ul>
    </div>
  )
}
