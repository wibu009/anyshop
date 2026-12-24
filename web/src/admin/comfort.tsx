import { useSyncExternalStore } from 'react'
import { changeDisplay, useDisplay } from './display'
import { Sign } from './sign'
import { changeLanguage, language, languages, type Language } from '../shared/i18n/language'
import { t } from '../shared/i18n/t'

const night = matchMedia('(prefers-color-scheme: dark)')
const useNight = () =>
  useSyncExternalStore(
    (listener) => {
      night.addEventListener('change', listener)
      return () => night.removeEventListener('change', listener)
    },
    () => night.matches,
  )

/** Language and brightness, one click away on every page. */
export function Comfort() {
  const { scheme } = useDisplay()
  const isNight = useNight()
  const isDark = scheme === 'dark' || (scheme === 'auto' && isNight)
  const label = isDark ? t('Light colors') : t('Dark colors')
  return (
    <div className="comfort">
      <select aria-label={t('Language')} value={language} onChange={(e) => changeLanguage(e.target.value as Language)}>
        {Object.entries(languages).map(([key, name]) => (
          <option key={key} value={key} lang={key}>
            {name}
          </option>
        ))}
      </select>
      <button type="button" className="plain" aria-label={label} title={label} onClick={() => changeDisplay({ scheme: isDark ? 'light' : 'dark' })}>
        <Sign name={isDark ? 'sun' : 'moon'} />
      </button>
    </div>
  )
}
