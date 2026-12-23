import type { Location } from './types'
import { Field } from '../../shared/ui/field'

export function LocationSelect(props: {
  locations?: Location[]
  value: string
  onChange: (id: string) => void
  error?: string
}) {
  return (
    <Field label="Location" error={props.error}>
      <select value={props.value} onChange={(e) => props.onChange(e.target.value)} required>
        <option value="">Choose…</option>
        {props.locations?.map((l) => (
          <option key={l.id} value={l.id}>
            {l.name}
          </option>
        ))}
      </select>
    </Field>
  )
}
