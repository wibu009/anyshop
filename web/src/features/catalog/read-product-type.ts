import type { AttributeKind, ProductTypeItem } from './types'
import type { Unit } from '../../shared/lib/units'

const units: string[] = ['Piece', 'Kilogram', 'Meter', 'Liter'] satisfies Unit[]

const kinds: string[] = ['Text', 'Number', 'YesNo', 'Choice'] satisfies AttributeKind[]
/** The server also reads a number from a text, and an AI may write one. */
const number = (value: unknown) => (typeof value === 'number' ? value : typeof value === 'string' && value.trim() && Number.isFinite(Number(value)) ? Number(value) : undefined)
const text = (value: unknown) => (typeof value === 'string' ? value : '')
const texts = (value: unknown[]) => value.filter((v): v is string => typeof v === 'string')
const objects = (value: unknown) =>
  Array.isArray(value) ? value.filter((v): v is Record<string, unknown> => typeof v === 'object' && v !== null) : []

/** Reads a product type from a draft. A draft can contain any mistake, so nothing about its shape is trusted. */
export function readProductType(value: Record<string, unknown>): ProductTypeItem {
  return {
    name: text(value.name),
    ...(typeof value.trackingMode === 'string' && { trackingMode: value.trackingMode }),
    ...(number(value.taxRate) !== undefined && { taxRate: number(value.taxRate) }),
    ...(units.includes(text(value.unit)) && { unit: value.unit as Unit }),
    ...(number(value.warrantyMonths) && { warrantyMonths: number(value.warrantyMonths) }),
    ...(value.isIngredient === true && { isIngredient: true }),
    attributes: objects(value.attributes).map((a) => ({
      key: text(a.key),
      name: text(a.name),
      kind: (kinds.includes(text(a.kind)) ? a.kind : 'Text') as AttributeKind,
      required: a.required === true,
      ...(Array.isArray(a.choices) && { choices: texts(a.choices) }),
    })),
    options: objects(value.options).map((o) => ({
      key: text(o.key),
      name: text(o.name),
      ...(Array.isArray(o.values) && { values: texts(o.values) }),
    })),
    extras: objects(value.extras).map((g) => ({
      key: text(g.key),
      name: text(g.name),
      required: g.required === true,
      most: number(g.most) ?? 1,
      items: objects(g.items).map((i) => ({ key: text(i.key), name: text(i.name), price: number(i.price) ?? 0 })),
    })),
  }
}
