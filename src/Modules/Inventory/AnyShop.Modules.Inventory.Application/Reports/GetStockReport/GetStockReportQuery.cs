using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Reports.GetStockReport;

/// <summary>What is in stock now, what it is worth, and what nobody buys.</summary>
[Requires(Permission.ViewReports)]
public sealed record GetStockReportQuery(Guid? LocationId) : IQuery<StockReport>;

/// <param name="Value">At what the goods cost. Empty for people who may not see costs.</param>
public sealed record StockReport(decimal? Value, IReadOnlyList<StockOfProduct> Products);

/// <param name="Value">The quantity times the average cost, or the cost of each piece with a serial number.</param>
/// <param name="LastSoldAt">Empty if it was never sold at these locations.</param>
/// <param name="FirstReceivedAt">So a new product does not look like one that nobody buys.</param>
public sealed record StockOfProduct(
    Guid VariantId, string Name, string Sku, decimal OnHand, decimal Reserved, decimal? Value, DateTimeOffset? LastSoldAt, DateTimeOffset? FirstReceivedAt);
