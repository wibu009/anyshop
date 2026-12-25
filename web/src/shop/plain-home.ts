import { shopName } from '../shared/lib/format'
import { t } from '../shared/i18n/t'

/** The start page of a shop that has not designed one yet. The designer begins with the same blocks. */
export const plainHome = (kinds: 'categories' | 'types' | undefined) => [
  { type: 'hero', title: shopName(), button: t('See all products'), link: '/products', layout: 'type' },
  { type: 'products', title: t('New'), sort: 'newest', count: 12 },
  ...(kinds ? [{ type: 'kinds', title: t('What are you looking for?'), layout: 'chips', ...(kinds === 'categories' && { show: 'categories' }) }] : []),
]
