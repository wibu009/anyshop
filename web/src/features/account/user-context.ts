import { createContext, useContext } from 'react'
import type { User } from './types'
import { t } from '../../shared/i18n/t'

export const UserContext = createContext<User | null>(null)

/** The signed-in user. Pages are only shown when there is one. */
export function useUser() {
  const user = useContext(UserContext)
  if (!user) throw new Error(t('Nobody is signed in.'))
  return user
}

/** For hiding what the server would refuse anyway. */
export const can = (user: User, ...anyOf: string[]) => anyOf.some((permission) => user.permissions.includes(permission))
