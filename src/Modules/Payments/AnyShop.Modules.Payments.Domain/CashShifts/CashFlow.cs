namespace AnyShop.Modules.Payments.Domain.CashShifts;

/// <summary>Everything that went through the drawer in one shift.</summary>
public sealed record CashFlow(decimal OpeningFloat, decimal Sales, decimal Refunds, decimal Added, decimal Removed)
{
    /// <summary>What the drawer should hold (rule 7.6).</summary>
    public decimal Expected => OpeningFloat + Sales + Added - Refunds - Removed;
}
