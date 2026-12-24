import { useEffect } from 'react'
import type { Location } from './types'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export function LocationSelect(props: {
  locations?: Location[]
  value: string
  onChange: (id: string) => void
  error?: string
}) {
  const { locations, value, onChange } = props
  // A shop with one location has nothing to choose.
  const only = locations?.length === 1 ? locations[0]!.id : undefined
  useEffect(() => {
    if (only && !value) onChange(only)
  }, [only, value, onChange])
  return (
    <Field label={t('Location')} error={props.error}>
      <select value={value} onChange={(e) => onChange(e.target.value)} required>
        <option value="">{t('Choose…')}</option>
        {locations?.map((l) => (
          <option key={l.id} value={l.id}>
            {l.name}
          </option>
        ))}
      </select>
    </Field>
  )
}
