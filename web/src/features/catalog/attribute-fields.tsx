import type { AttributeDefinition } from './types'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export type Values = Record<string, string | boolean>

/** One input per attribute of the chosen product type. */
function AttributeInput(props: {
  definition: AttributeDefinition
  value: string | boolean | undefined
  onChange: (value: string | boolean) => void
}) {
  const { definition, value, onChange } = props
  const text = typeof value === 'string' ? value : ''
  switch (definition.kind) {
    case 'YesNo':
      return (
        <select
          value={value === undefined || value === '' ? '' : String(value)}
          onChange={(e) => onChange(e.target.value === '' ? '' : e.target.value === 'true')}
          required={definition.required}
        >
          <option value="">{t('Choose…')}</option>
          <option value="true">{t('Yes')}</option>
          <option value="false">{t('No')}</option>
        </select>
      )
    case 'Choice':
      return (
        <select value={text} onChange={(e) => onChange(e.target.value)} required={definition.required}>
          <option value="">{t('Choose…')}</option>
          {definition.choices.map((choice) => (
            <option key={choice}>{choice}</option>
          ))}
        </select>
      )
    default:
      return (
        <input
          value={text}
          onChange={(e) => onChange(e.target.value)}
          required={definition.required}
          inputMode={definition.kind === 'Number' ? 'decimal' : undefined}
          maxLength={500}
        />
      )
  }
}

/** The form that a product type generates. */
export function AttributeFields(props: {
  attributes: AttributeDefinition[]
  values: Values
  onChange: (values: Values) => void
  errorOf?: (key: string) => string | undefined
}) {
  const { attributes, values, onChange, errorOf } = props
  return attributes.map((a) => (
    <Field key={a.key} label={a.required ? a.name : t('{name} (optional)', { name: a.name })} error={errorOf?.(a.key)}>
      <AttributeInput
        definition={a}
        value={values[a.key]}
        onChange={(value) => onChange({ ...values, [a.key]: value })}
      />
    </Field>
  ))
}
