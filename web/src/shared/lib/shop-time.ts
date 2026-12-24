import { shopTimeZone } from './format'

/** What a clock in the shop shows at this moment, such as 2027-02-06T00:00. */
export function toWall(moment: Date) {
  // Swedish writes dates like computers do.
  return moment.toLocaleString('sv', { dateStyle: 'short', timeStyle: 'short', timeZone: shopTimeZone() }).replace(' ', 'T')
}

/** The moment when a clock in the shop shows this. */
export function fromWall(wall: string) {
  const wanted = Date.parse(`${wall}Z`)
  let moment = wanted
  // The second round is for the days when the clocks change.
  for (let i = 0; i < 2; i++) moment += wanted - Date.parse(`${toWall(new Date(moment))}Z`)
  return new Date(moment)
}
