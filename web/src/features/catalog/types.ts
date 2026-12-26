import type { Unit } from '../../shared/lib/units'
import type { Decimal } from '../../shared/api/types'
import type { ExtraGroup } from '../../shared/lib/extras'

export type AttributeKind = 'Text' | 'Number' | 'YesNo' | 'Choice'

export interface AttributeDefinition {
  key: string
  name: string
  kind: AttributeKind
  required: boolean
  choices: string[]
  isArchived: boolean
}

export interface OptionDefinition {
  key: string
  name: string
  /** Suggestions. A product may use other values. */
  values: string[]
  isArchived: boolean
}

export interface ProductType {
  id: string
  key: string
  name: string
  trackingMode: string
  unit: Unit
  /** 0 for no warranty. */
  warrantyMonths: number
  taxRate: Decimal
  attributes: AttributeDefinition[]
  options: OptionDefinition[]
  extras: ExtraGroup[]
  /** Only used to make other things. Nobody sells it. */
  isIngredient: boolean
  isArchived: boolean
}

/** A product type as the configuration describes it. */
export interface ProductTypeItem {
  name: string
  trackingMode?: string
  unit?: Unit
  warrantyMonths?: number
  taxRate?: number
  isIngredient?: boolean
  attributes: { key: string; name: string; kind: AttributeKind; required?: boolean; choices?: string[] | null }[]
  options?: { key: string; name: string; values?: string[] }[]
  extras?: { key: string; name: string; required?: boolean; most?: number; items: { key: string; name: string; price?: number }[] }[]
}

export interface Variant {
  id: string
  sku: string
  price: Decimal
  /** What it costs at the counter now, if an event makes it cheaper. */
  salePrice: Decimal | null
  /** null for people who may not see costs. */
  averageCost: Decimal | null
  options: Record<string, string>
  barcode: string | null
  /** Grams of one piece with its box, for the fee of a carrier. */
  weight: number | null
  isArchived: boolean
}

export interface Product {
  id: string
  productTypeId: string
  name: string
  attributes: Record<string, string | number | boolean>
  variants: Variant[]
  description: string
  /** Customers of the web shop see it. */
  isOnline: boolean
  imageIds: string[]
  /** Its address in the web shop. */
  slug: string | null
  categoryId: string | null
  /** How many of each variant customers can order before the goods are there. */
  preorderMost: Decimal | null
  expectedOn: string | null
}

/** A shelf on which people look for products. */
export interface Category {
  id: string
  name: string
  /** With the one that it is in, such as "Drinks > Tea". */
  path: string
  parentId: string | null
  slug: string
  position: number
}

/** What a variant or an extra is made of. */
export interface Recipe {
  variantId: string | null
  /** For example `topping/pearls`, for every product of the type. */
  extraId: string | null
  items: { ingredientId: string; amount: Decimal }[]
}
