/** What each permission means, in words for the owner. The server decides what they allow. */
export const permissionNames: Record<string, string> = {
  Sell: 'Sell at the counter',
  TakeReturns: 'Take goods back and exchange them',
  AllowLateReturns: 'Make an exception for late returns',
  ManageCash: 'Open and close cash shifts, add and remove cash',
  ViewOrders: 'See all orders of their locations',
  ViewLedger: 'See the stock ledger',
  ViewCosts: 'See costs and profit',
  ReceiveGoods: 'Receive goods and manage suppliers',
  AdjustStock: 'Count stock, write off damaged and lost goods',
  ManageProducts: 'Add products, change prices and barcodes',
  PrepareConfiguration: 'Prepare changes of the configuration',
  PublishConfiguration: 'Approve and publish the configuration',
  ViewAuditLog: 'See the audit log of the whole shop, also of other locations',
}
