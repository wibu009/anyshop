import { useEffect } from 'react'
import { Field } from './field'
import { useLoad } from '../hooks/use-load'
import { t } from '../i18n/t'

export interface Place {
  province: string
  ward: string
}

/** The province and its wards, from the lists of the country. Carriers only find an address whose names are exactly right. */
export function PlaceFields({ place, onChange, error }: { place: Place; onChange: (place: Place) => void; error?: string }) {
  const { data, error: loadError } = useLoad<Record<string, string[]>>('/web-shop/places')
  const wards = data?.[place.province] ?? []
  // What the browser remembers can be from another list.
  const isGone = data !== undefined && place.ward !== '' && !wards.includes(place.ward)
  useEffect(() => {
    if (isGone) onChange({ ...place, ward: '' })
  }, [isGone, onChange, place])
  return (
    <div className="place-fields">
      <Field label={t('Province or city')} error={loadError ? t('The list could not be loaded. Check your connection.') : undefined}>
        <select value={place.province} onChange={(e) => onChange({ province: e.target.value, ward: '' })} required autoComplete="address-level1">
          <option value="">{t('Choose…')}</option>
          {Object.keys(data ?? {}).map((name) => (
            <option key={name}>{name}</option>
          ))}
        </select>
      </Field>
      <Field label={t('Ward or commune, since July 2025')} error={error}>
        <select value={isGone ? '' : place.ward} onChange={(e) => onChange({ ...place, ward: e.target.value })} required disabled={!place.province} autoComplete="address-level2">
          <option value="">{t('Choose…')}</option>
          {wards.map((name) => (
            <option key={name}>{name}</option>
          ))}
        </select>
      </Field>
    </div>
  )
}
