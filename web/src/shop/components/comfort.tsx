import { Icon } from './icon'
import { chooseBrightness } from '../brightness'
import { isDark } from '../color'
import { useShop } from '../shop-context'
import { changeLanguage, language, languages, type Language } from '../../shared/i18n/language'
import { t } from '../../shared/i18n/t'
import { isPreview } from '../preview'
import { isSharedDraft } from '../shared-draft'

/** Switches between light and dark, and remembers it for the next visit. */
export function BrightnessButton() {
  const { theme } = useShop().front
  // A design is looked at the way it is.
  if (theme.brightness === false || isPreview || isSharedDraft) return null
  const next = isDark(String(theme.page)) ? 'light' : 'dark'
  const label = next === 'dark' ? t('Dark colors') : t('Light colors')
  return (
    <button type="button" className="brightness" aria-label={label} title={label} onClick={() => chooseBrightness(next)}>
      <Icon name={next === 'dark' ? 'moon' : 'sun'} />
    </button>
  )
}

export function LanguageChoice() {
  return (
    <label className="language">
      <span className="hidden">{t('Language')}</span>
      <select value={language} onChange={(e) => changeLanguage(e.target.value as Language)}>
        {Object.entries(languages).map(([key, name]) => (
          <option key={key} value={key} lang={key}>
            {name}
          </option>
        ))}
      </select>
    </label>
  )
}
