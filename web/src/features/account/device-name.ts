import { t } from '../../shared/i18n/t'

/** "Chrome on Windows" from the server, in the language of the person. */
export const deviceName = (device: string) => {
  const [browser, system] = device.split(' on ')
  return system ? t('{browser} on {system}', { browser, system }) : device === 'Unknown browser' ? t('Unknown browser') : device
}
