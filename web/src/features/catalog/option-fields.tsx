import type { ProductTypeItem } from './types'
import { Field } from '../../shared/ui/field'

/** One field per option, such as size. Every combination of the values becomes a variant. */
export function OptionFields(props: {
  options: NonNullable<ProductTypeItem['options']>
  values: Record<string, string>
  onChange: (values: Record<string, string>) => void
  errorOf?: (key: string) => string | undefined
}) {
  const { options, values, onChange, errorOf } = props
  return options.map((option) => (
    <Field key={option.key} label={`${option.name} (separate values with commas)`} error={errorOf?.(option.key)}>
      <input
        value={values[option.key] ?? ''}
        placeholder={option.values?.join(', ')}
        onChange={(e) => onChange({ ...values, [option.key]: e.target.value })}
      />
    </Field>
  ))
}
