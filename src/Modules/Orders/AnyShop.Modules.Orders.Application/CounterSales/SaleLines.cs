using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.CounterSales;

public sealed record SaleLine(Guid VariantId, decimal? Quantity);

/// <summary>What a quote and a sale share, so both always calculate the same total.</summary>
internal static class SaleLines
{
    private const int MaxLines = 200;

    public static void Validate(IReadOnlyList<SaleLine>? saleLines, InputChecks checks)
    {
        var lines = checks.Items(saleLines, "lines");
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A sale needs 1 to {MaxLines} products.");
        checks.That(lines.DistinctBy(l => l.VariantId).Count() == lines.Count, "lines",
            "A product appears twice. Change its quantity instead.");
        foreach (var (index, line) in lines.Index())
        {
            Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
        }
    }

    public static List<OrderLine> Price(
        IReadOnlyList<SaleLine> lines, IReadOnlyDictionary<Guid, VariantInfo> variants, Currency currency) =>
        [.. lines.Select((line, index) =>
        {
            var variant = variants[line.VariantId];
            return OrderLine.Create(index + 1, variant.Id, variant.ProductName, variant.Sku, line.Quantity!.Value,
                variant.Price, variant.AverageCost, currency);
        })];
}
