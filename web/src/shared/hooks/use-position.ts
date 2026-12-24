import { useCallback, useState } from 'react'
import type { MapPoint } from '../lib/journey'
import { t } from '../i18n/t'

/** Why the browser does not say where it is, in words that help. */
export const positionProblem = (error: GeolocationPositionError) =>
  error.code === error.PERMISSION_DENIED
    ? t('The browser may not see where you are. Allow it in the settings of the browser for this page.')
    : t('This device does not know where it is right now. Try it again outside.')

/** Asks the device once where it is. */
export function usePosition() {
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState('')
  const ask = useCallback((onFound: (point: MapPoint) => void) => {
    setProblem('')
    if (!('geolocation' in navigator)) return setProblem(t('This browser cannot say where it is.'))
    setBusy(true)
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => {
        setBusy(false)
        onFound({ latitude: coords.latitude, longitude: coords.longitude })
      },
      (error) => {
        setBusy(false)
        setProblem(positionProblem(error))
      },
      { enableHighAccuracy: true, timeout: 15_000 },
    )
  }, [])
  return { busy, problem, ask }
}
