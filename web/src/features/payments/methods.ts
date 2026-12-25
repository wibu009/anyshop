import { t } from '../../shared/i18n/t'

/** How money moved, in words. */
export const methods: Record<string, string> = {
  Cash: t('Cash'),
  Exchange: t('Exchange'),
  BankTransfer: t('Bank transfer'),
  CashOnDelivery: t('Cash to the carrier'),
  Gateway: t('Online'),
  GiftCard: t('Gift card'),
}
