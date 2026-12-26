namespace AnyShop.Modules.Inventory.Domain.WriteOffs;

public enum WriteOffReason
{
    Damaged,
    Lost,

    /// <summary>Used for a repair that the customer does not pay (rule 7.13).</summary>
    Repair,
}
