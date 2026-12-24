import { t } from '../../shared/i18n/t'

/** What each permission means, in words for the owner. The server decides what they allow. */
export const permissionNames: Record<string, string> = {
  Sell: t('Sell at the counter'),
  TakeTransfers: t('Take bank transfers at the counter, after looking at the bank account'),
  TakeReturns: t('Take goods back and exchange them'),
  AllowLateReturns: t('Make an exception for late returns'),
  ManageCash: t('Open and close cash shifts, add and remove cash'),
  ViewOrders: t('See all orders of their locations'),
  ViewLedger: t('See the stock ledger'),
  ViewCosts: t('See costs and profit'),
  ReceiveGoods: t('Receive goods and manage suppliers'),
  PaySuppliers: t('Pay suppliers, and see what the shop owes them'),
  MoveStock: t('Send goods to another location, and receive what arrives. What is missing then is written off'),
  AdjustStock: t('Count stock, write off damaged and lost goods'),
  ManageProducts: t('Add products, change prices and barcodes'),
  PrepareConfiguration: t('Prepare changes of the configuration'),
  PublishConfiguration: t('Approve and publish the configuration'),
  ManageOnlineOrders: t('Pack, send, hand over and cancel online orders'),
  Deliver: t('Bring orders to customers: see the addresses of the own deliveries, and share the position on the way'),
  ViewContacts: t('See full phone numbers and addresses of customers, and remove them'),
  ConfirmPayments: t('Record bank transfers and payouts of carriers, and ask for refunds'),
  ApproveRefunds: t('Approve refunds to bank accounts that someone else asked for'),
  ReviewOfflineSales: t('Decide about sales without a connection that do not fit'),
  ViewReports: t('See reports about sales, money and stock'),
  KeepBooks: t('See and download the books with all costs, write down expenses and money that moved, close periods'),
  ViewAuditLog: t('See the audit log of the whole shop, also of other locations'),
}
