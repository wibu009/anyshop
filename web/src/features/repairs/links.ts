/** The secrets of the links that this browser has just made. The server only has a hash, so nobody can look one up later. */
const secrets = new Map<string, string>()

export const rememberLink = (repairId: string, secret: string) => void secrets.set(repairId, secret)

export function linkOf(repairId: string) {
  const secret = secrets.get(repairId)
  return secret && `${window.location.origin}/repair#${secret}`
}
