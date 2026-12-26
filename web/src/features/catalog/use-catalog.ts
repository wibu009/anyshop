import type { Unit } from '../../shared/lib/units'
import { useCallback } from 'react'
import type { Product, ProductType, Variant } from './types'
import { useLoad } from '../../shared/hooks/use-load'
import type { ExtraGroup } from '../../shared/lib/extras'

export interface CatalogItem extends Variant {
  product: Product
  /** The product with its options, such as "Tee, M, Red". */
  name: string
  hasSerials: boolean
  unit: Unit
  /** Everything that arrives has an expiry date. */
  hasBatches: boolean
  /** False for what is made when somebody orders it. */
  hasStock: boolean
  /** Selling it takes its parts out of the stock. */
  isBundle: boolean
  /** What a customer can choose for one piece. */
  extras: ExtraGroup[]
  /** Only used to make other things. Nobody sells it. */
  isIngredient: boolean
}

const typeOf = (types: ProductType[], product: Product) => types.find((t) => t.id === product.productTypeId)

/** Every variant with what other pages need to show and choose it. */
export function useCatalog() {
  const products = useLoad<Product[]>('/products')
  const types = useLoad<ProductType[]>('/product-types')
  const [reloadProducts, reloadTypes] = [products.reload, types.reload]
  const reload = useCallback(async () => void (await Promise.all([reloadProducts(), reloadTypes()])), [reloadProducts, reloadTypes])
  const items: CatalogItem[] =
    products.data && types.data
      ? products.data.flatMap((product) =>
          product.variants.map((variant) => ({
            ...variant,
            product,
            name: [product.name, ...Object.values(variant.options)].join(', '),
            hasSerials: typeOf(types.data!, product)?.trackingMode === 'Serial',
            unit: typeOf(types.data!, product)?.unit ?? 'Piece',
            hasBatches: typeOf(types.data!, product)?.trackingMode === 'Batch',
            hasStock: !['None', 'Bundle'].includes(typeOf(types.data!, product)?.trackingMode ?? ''),
            isBundle: typeOf(types.data!, product)?.trackingMode === 'Bundle',
            extras: typeOf(types.data!, product)?.extras ?? [],
            isIngredient: typeOf(types.data!, product)?.isIngredient ?? false,
          })),
        )
      : []
  return {
    items,
    /** For pages that sell. */
    forSale: items.filter((item) => !item.isIngredient),
    /** For pages about the stock. */
    stocked: items.filter((item) => item.hasStock),
    find: (variantId: string) => items.find((item) => item.id === variantId),
    products: products.data,
    types: types.data,
    error: products.error ?? types.error,
    reload,
  }
}
