import { addAmounts } from './amounts'

/** What a customer chooses for one piece while buying it, such as a topping. */
export interface ExtraGroup {
  key: string
  name: string
  required: boolean
  /** How many things of this group one piece can have. */
  most: number
  items: { key: string; name: string; price: string }[]
}

const idOf = (group: ExtraGroup, item: { key: string }) => `${group.key}/${item.key}`

export const extrasOf = (groups: ExtraGroup[], chosen: string[] = []) =>
  groups.flatMap((group) => group.items.map((item) => ({ ...item, id: idOf(group, item), group: group.name }))).filter((item) => chosen.includes(item.id))

/** The price of one piece with everything that was chosen for it. */
export const priceWith = (price: string, groups: ExtraGroup[], chosen?: string[]) => addAmounts([price, ...extrasOf(groups, chosen).map((e) => e.price)])

/** The same text that the server writes on the order. */
export const describeExtras = (groups: ExtraGroup[], chosen?: string[]) =>
  groups
    .map((group) => [group.name, extrasOf([group], chosen).map((e) => e.name).join(' + ')] as const)
    .filter(([, names]) => names)
    .map(([name, names]) => `${name}: ${names}`)
    .join(', ')

export const missingExtras = (groups: ExtraGroup[], chosen?: string[]) => groups.filter((g) => g.required && extrasOf([g], chosen).length === 0)

/** What the shop offers no more, or more than it allows. */
export const isOutdated = (groups: ExtraGroup[], chosen: string[] = []) =>
  extrasOf(groups, chosen).length < chosen.length || groups.some((g) => extrasOf([g], chosen).length > g.most)

/** Chooses something, or takes it back. Where only one thing is possible, the new one replaces the old one. */
export function toggleExtra(group: ExtraGroup, chosen: string[], item: { key: string }) {
  const id = idOf(group, item)
  if (chosen.includes(id)) return group.required && group.most === 1 ? chosen : chosen.filter((c) => c !== id)
  return group.most === 1 ? [...chosen.filter((c) => !c.startsWith(`${group.key}/`)), id] : [...chosen, id]
}

/** Tells lines of the same product apart. */
export const lineKey = (line: { variantId: string; extras?: string[]; note?: string }) => JSON.stringify([line.variantId, [...(line.extras ?? [])].sort(), line.note?.trim() ?? ''])
