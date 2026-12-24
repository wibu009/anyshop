using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Reports.GetSalesReport;

/// <summary>What customers got and what came back. A sale counts on the day the customer got the goods, a return on the day it came back.</summary>
/// <param name="From">Today if it is empty.</param>
/// <param name="To">The last day, included.</param>
/// <param name="LocationId">Empty for all locations that the person works at.</param>
[Requires(Permission.ViewReports)]
public sealed record GetSalesReportQuery(DateOnly? From, DateOnly? To, Guid? LocationId) : IQuery<SalesReport>;

/// <param name="MoreProducts">How many products are not in the list, because it shows the best ones only.</param>
public sealed record SalesReport(
    DateOnly From, DateOnly To, DateOnly Today, SalesFigures Total, IReadOnlyList<SalesOfDay> Days, IReadOnlyList<SalesOfProduct> Products, int MoreProducts);

/// <param name="Sold">What customers paid or owe for goods, with tax and after discounts.</param>
/// <param name="Returned">The part of it that came back.</param>
/// <param name="Tax">The tax in what customers kept.</param>
/// <param name="Net">Sold minus returned and tax.</param>
/// <param name="Discounts">What customers saved.</param>
/// <param name="DeliveryFees">Not a part of the other figures.</param>
/// <param name="Cost">What the goods cost that customers kept, or that came back broken or got lost. Empty for people who may not see costs.</param>
/// <param name="Profit">Net minus cost.</param>
public sealed record SalesFigures(
    int Orders, decimal Sold, decimal Returned, decimal Tax, decimal Net, decimal Discounts, decimal DeliveryFees, decimal? Cost, decimal? Profit);

public sealed record SalesOfDay(DateOnly Day, SalesFigures Figures);

/// <param name="Quantity">Sold minus returned.</param>
public sealed record SalesOfProduct(Guid VariantId, string Name, string Sku, decimal Quantity, decimal Net, decimal? Profit);
