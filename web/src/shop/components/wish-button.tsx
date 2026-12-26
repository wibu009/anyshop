import { Icon } from './icon'
import { setWish, useWishes } from '../account'
import { useShop } from '../shop-context'
import { isPreview } from '../preview'
import { t } from '../../shared/i18n/t'

/** Remembers a product, also without an account. */
export function WishButton({ productId, name, hasText }: { productId: string; name: string; hasText?: boolean }) {
  const { front } = useShop()
  const isWished = useWishes().includes(productId)
  if (!front.hasAccounts) return null
  return (
    <button type="button" className={hasText ? 'wish-line plain' : 'wish'} aria-pressed={isWished} disabled={isPreview} aria-label={t('Remember {name}', { name })} onClick={() => void setWish(productId, !isWished)}>
      <Icon name="heart" /> {hasText && (isWished ? t('On your wish list') : t('Remember it'))}
    </button>
  )
}
