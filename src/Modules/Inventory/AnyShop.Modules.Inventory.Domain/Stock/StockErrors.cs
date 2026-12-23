using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Stock;

public static class StockErrors
{
    public static Error Insufficient(string productName, string sku, decimal onHand, decimal requested) =>
        Error.Conflict("insufficient_stock",
            $"Not enough stock of \"{productName}\" ({sku}): {DecimalText.Format(onHand)} available, "
            + $"{DecimalText.Format(requested)} requested.");
}
