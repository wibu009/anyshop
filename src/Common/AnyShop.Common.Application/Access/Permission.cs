namespace AnyShop.Common.Application.Access;

/// <summary>What a role can allow. A new kind of work gets a new permission, and no role has it until the owner adds it.</summary>
public enum Permission
{
    /// <summary>Sell at the counter.</summary>
    Sell,

    /// <summary>Take goods back and exchange them.</summary>
    TakeReturns,

    /// <summary>Make an exception for goods that come back too late (rule 7.8).</summary>
    AllowLateReturns,

    /// <summary>Open and close cash shifts, and add or remove cash.</summary>
    ManageCash,

    ViewOrders,

    /// <summary>See the stock ledger.</summary>
    ViewLedger,

    /// <summary>See what goods cost and what a sale earned.</summary>
    ViewCosts,

    /// <summary>Receive goods and manage suppliers.</summary>
    ReceiveGoods,

    /// <summary>Count stock, and write off damaged and lost goods.</summary>
    AdjustStock,

    /// <summary>Add products and change prices and barcodes.</summary>
    ManageProducts,

    /// <summary>Prepare changes of the configuration.</summary>
    PrepareConfiguration,

    /// <summary>Approve, publish and roll back the configuration.</summary>
    PublishConfiguration,

    ViewAuditLog,

    /// <summary>Pack, send, hand over and cancel orders from the web shop.</summary>
    ManageOnlineOrders,

    /// <summary>See full phone numbers and addresses of customers, and remove them.</summary>
    ViewContacts,

    /// <summary>Record money that arrived by bank transfer or from a carrier, and ask for refunds.</summary>
    ConfirmPayments,

    /// <summary>Approve refunds to bank accounts that someone else asked for (rule 6.6).</summary>
    ApproveRefunds,

    /// <summary>Decide about sales without a connection that do not fit (rule 8).</summary>
    ReviewOfflineSales,

    /// <summary>See what the shop sold and what is in stock. The profit also needs <see cref="ViewCosts"/>.</summary>
    ViewReports,

    /// <summary>See and download the books for the accountant, write down expenses, and close a period. It shows costs.</summary>
    KeepBooks,

    /// <summary>Take a bank transfer at the counter, after seeing that the money arrived (rule 6.3).</summary>
    TakeTransfers,

    /// <summary>Send goods to another location, and receive what arrives (rule 3.7).</summary>
    MoveStock,

    /// <summary>Bring orders to customers: see the addresses of the own deliveries, share the own position, and report what happened.</summary>
    Deliver,

    /// <summary>Pay suppliers, and see what the shop owes them.</summary>
    PaySuppliers,

    /// <summary>Change customers, see everything they bought, correct their points, and decide how much they may owe.</summary>
    ManageCustomers,

    /// <summary>Let a customer take goods and pay later, up to the limit of this customer.</summary>
    SellOnCredit,

    /// <summary>See what has to be made, and mark it as made (rule 5.23). Selling includes it.</summary>
    MakeOrders,

    /// <summary>Take in what customers bring for a repair, say how far it is, use goods for it, and give it back (rule 7.12).</summary>
    RepairGoods,
}
