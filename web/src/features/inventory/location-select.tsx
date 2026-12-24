import { useEffect } from 'react'
import { inTransitId, type Location } from './types'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

/** The name of any location, also of one that is closed. */
export const locationName = (locations: Location[] | undefined, id: string) => (id === inTransitId ? t('On the way#goods') : locations?.find((l) => l.id === id)?.name)

export function LocationSelect(props: {
  locations?: Location[]
  value: string
  onChange: (id: string) => void
  error?: string
  label?: string
}) {
  const { value, onChange } = props
  const locations = props.locations?.filter((l) => !l.isClosed)
  // A shop with one location has nothing to choose.
  const only = locations?.length === 1 ? locations[0]!.id : undefined
  useEffect(() => {
    if (only && !value) onChange(only)
  }, [only, value, onChange])
  return (
    <Field label={props.label ?? t('Location')} error={props.error}>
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
