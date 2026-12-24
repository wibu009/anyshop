import type { ProductSummary } from './types'

/** What a list has shown already, so the page of a product has something to show at once. */
const known = new Map<string, ProductSummary>()

export const rememberProduct = (product: ProductSummary) => void known.set(product.slug, product)

export const knownProduct = (slug: string) => known.get(slug)
