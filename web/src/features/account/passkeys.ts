import { api } from '../../shared/api/client'
import { t } from '../../shared/i18n/t'

interface Challenge {
  challengeId: string
  options: object
}

export const canUsePasskeys = () => typeof PublicKeyCredential !== 'undefined' && 'parseCreationOptionsFromJSON' in PublicKeyCredential

/** The person closed the dialog, or the device has no passkey for this shop. The browser does not say which. */
class PasskeyStoppedError extends Error {
  constructor() {
    super(t('The device did not finish. Try again, and choose a passkey that belongs to this shop.'))
  }
}

async function answer(challenge: Challenge, ask: () => Promise<Credential | null>) {
  if (!canUsePasskeys()) throw new Error(t('This browser cannot use passkeys. Update it, or use another one.'))
  const credential = await ask().catch((e: unknown) => {
    if (e instanceof DOMException && e.name === 'InvalidStateError') throw new Error(t('This device already has a passkey for your account.'))
    return null
  })
  if (!(credential instanceof PublicKeyCredential)) throw new PasskeyStoppedError()
  return { challengeId: challenge.challengeId, credential: JSON.stringify(credential.toJSON()) }
}

async function prove(path: string) {
  const challenge = await api.post<Challenge>(path)
  return answer(challenge, () =>
    navigator.credentials.get({
      publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(challenge.options as PublicKeyCredentialRequestOptionsJSON),
    }),
  )
}

export const signInWithPasskey = async () =>
  api.post<void>('/auth/sign-in/passkey/finish', await prove('/auth/sign-in/passkey/start'))

export const confirmWithPasskey = async () => api.post<void>('/auth/confirm', await prove('/auth/confirm/start'))

export async function createPasskey() {
  const challenge = await api.post<Challenge>('/auth/passkeys/start')
  return answer(challenge, () =>
    navigator.credentials.create({
      publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(challenge.options as PublicKeyCredentialCreationOptionsJSON),
    }),
  )
}
