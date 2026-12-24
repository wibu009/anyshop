using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Reports.GetLastSales;

/// <summary>When customers last got each product. The stock ledger cannot say that: it also has goods that a carrier brought back.</summary>
[Requires(Permission.ViewReports)]
public sealed record GetLastSalesQuery(Guid? LocationId) : IQuery<IReadOnlyList<LastSale>>;

public sealed record LastSale(Guid VariantId, DateTimeOffset At);
