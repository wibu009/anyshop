import { t } from '../../shared/i18n/t'

/** Where an order came from. */
export const sourceNames: Record<string, string> = {
  Web: t('Web shop'),
  Phone: t('Phone call'),
  Zalo: 'Zalo',
  Facebook: 'Facebook',
  Instagram: 'Instagram',
  TikTok: 'TikTok',
  InPerson: t('In person'),
  Other: t('Something else'),
  Shopee: 'Shopee',
  TikTokShop: 'TikTok Shop',
}

/** What the staff can choose. The others come by themselves. */
export const staffSources = Object.entries(sourceNames).filter(([key]) => !['Web', 'Shopee', 'TikTokShop'].includes(key))
