import { useCallback } from 'react'
import type { Product, ProductType, Variant } from './types'
import { useLoad } from '../../shared/hooks/use-load'

export interface CatalogItem extends Variant {
  product: Product
  /** The product with its options, such as "Tee, M, Red". */
  name: string
  hasSerials: boolean
  /** False for what is made when somebody orders it. */
  hasStock: boolean
}

const modeOf = (types: ProductType[], product: Product) => types.find((t) => t.id === product.productTypeId)?.trackingMode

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
            hasSerials: modeOf(types.data!, product) === 'Serial',
            hasStock: modeOf(types.data!, product) !== 'None',
          })),
        )
      : []
  return {
    items,
    /** For pages about the stock. */
    stocked: items.filter((item) => item.hasStock),
    find: (variantId: string) => items.find((item) => item.id === variantId),
    products: products.data,
    types: types.data,
    error: products.error ?? types.error,
    reload,
  }
}
