import type { Decimal } from '../../shared/api/types'

export type AttributeKind = 'Text' | 'Number' | 'YesNo' | 'Choice'

export interface AttributeDefinition {
  key: string
  name: string
  kind: AttributeKind
  required: boolean
  choices: string[]
}

export interface ProductType {
  id: string
  name: string
  trackingMode: string
  attributes: AttributeDefinition[]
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
