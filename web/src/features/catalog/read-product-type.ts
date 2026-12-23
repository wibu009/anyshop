import type { AttributeKind, ProductTypeItem } from './types'

const kinds: string[] = ['Text', 'Number', 'YesNo', 'Choice'] satisfies AttributeKind[]
const text = (value: unknown) => (typeof value === 'string' ? value : '')

/** Reads a product type from a draft. A draft can contain any mistake, so nothing about its shape is trusted. */
export function readProductType(value: Record<string, unknown>): ProductTypeItem {
  const attributes = Array.isArray(value.attributes) ? (value.attributes as unknown[]) : []
  return {
    name: text(value.name),
    ...(typeof value.trackingMode === 'string' && { trackingMode: value.trackingMode }),
    attributes: attributes
      .filter((a): a is Record<string, unknown> => typeof a === 'object' && a !== null)
      .map((a) => ({
        key: text(a.key),
        name: text(a.name),
        kind: (kinds.includes(text(a.kind)) ? a.kind : 'Text') as AttributeKind,
        required: a.required === true,
        ...(Array.isArray(a.choices) && { choices: a.choices.filter((c): c is string => typeof c === 'string') }),
      })),
  }
}
