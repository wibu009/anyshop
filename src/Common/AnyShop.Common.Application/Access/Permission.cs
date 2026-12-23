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
}
