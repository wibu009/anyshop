using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Stock;

public static class MovingAverage
{
    /// <summary>The average cost after goods come in (rules 4.2 and 4.4).</summary>
    /// <param name="onHand">Stock across the whole shop before the goods arrive.</param>
    public static decimal After(decimal onHand, decimal averageCost, decimal quantity, decimal unitCost) =>
        onHand <= 0
            ? unitCost
            : UnitCost.Round(((onHand * averageCost) + (quantity * unitCost)) / (onHand + quantity));
}
