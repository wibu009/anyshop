namespace AnyShop.Modules.Inventory.Domain.GoodsReceipts;

/// <summary>How a supplier gets the money for goods that arrive.</summary>
public enum ReceiptPayment
{
    /// <summary>Nobody has paid yet, so the shop owes it.</summary>
    Later,
    Bank,
    Drawer,

    /// <summary>The owner paid it privately.</summary>
    Owner,
}
