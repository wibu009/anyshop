import type { Decimal } from '../../shared/api/types'

export type AttributeKind = 'Text' | 'Number' | 'YesNo' | 'Choice'

export interface AttributeDefinition {
  key: string
  name: string
  kind: AttributeKind
  required: boolean
  choices: string[]
  isArchived: boolean
}

export interface ProductType {
  id: string
  key: string
  name: string
  trackingMode: string
  attributes: AttributeDefinition[]
  isArchived: boolean
}

/** A product type as the configuration describes it. */
export interface ProductTypeItem {
  name: string
  trackingMode?: string
  attributes: { key: string; name: string; kind: AttributeKind; required?: boolean; choices?: string[] | null }[]
}

export interface Variant {
  id: string
  sku: string
  price: Decimal
  averageCost: Decimal
}

export interface Product {
  id: string
  productTypeId: string
  name: string
  attributes: Record<string, string | number | boolean>
  variants: Variant[]
}
