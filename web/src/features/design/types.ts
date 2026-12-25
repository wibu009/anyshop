import type { Item } from '../configuration/types'

/** One thing that can be designed, as the server describes it. */
export interface Field {
  key: string
  name: string
  group: string
  description: string
  kind: 'Choice' | 'Color' | 'Number' | 'YesNo' | 'Text' | 'LongText' | 'Link' | 'Image' | 'Video' | 'ProductType' | 'Product' | 'Moment' | 'List'
  default: unknown
  choices: { value: string; name: string }[] | null
  min: number | string | null
  max: number | string | null
  step: number | string | null
  unit: string | null
  maxLength: number | null
  maxItems: number | null
  fields: Field[] | null
  /** The input is only shown while another field has one of these values. */
  onlyIf: { field: string; values: string[] } | null
}

export interface BlockDefinition {
  type: string
  name: string
  description: string
  fields: Field[]
}

export interface DesignFields {
  theme: Field[]
  page: Field[]
  event: Field[]
  blocks: BlockDefinition[]
  /** So many blocks fit on one page. */
  mostBlocks: number
}

export interface Media {
  id: string
  description: string
  width: number
  height: number
  size: number
  isArchived: boolean
  createdAt: string
}

/** What someone is designing: only the values that differ from the defaults. */
export interface Design {
  theme: Item
  pages: Record<string, Item>
  events: Record<string, Item>
}

/** Fills in the defaults, the way the server does it for visitors. */
export const complete = (fields: Field[], value: Item): Item =>
  Object.fromEntries(
    fields.map((field) => {
      const given = value[field.key] ?? field.default
      return [field.key, field.kind === 'List' && field.fields ? (given as Item[]).map((item) => complete(field.fields!, item)) : given]
    }),
  )

/** How long a text can be. In a list, its place says the item and the field, such as "items.2.title". */
export function mostLetters(block: BlockDefinition | undefined, place: string) {
  const [key, , inner] = place.split('.')
  const field = block?.fields.find((f) => f.key === key)
  return (inner ? field?.fields?.find((f) => f.key === inner) : field)?.maxLength ?? 500
}

export const blocksOf = (page: Item) => (page.blocks as Item[] | undefined) ?? []
