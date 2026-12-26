using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

/// <param name="IsForTable">A table orders it and pays later, so it has the prices of the shelf.</param>
[Requires(Permission.Sell)]
public sealed record QuoteSaleQuery(Guid LocationId, List<SaleLine>? Lines, Discount? Discount, string? Code = null, Guid? CustomerId = null, Guid? TabId = null, long? Points = null, bool IsForTable = false) : IQuery<QuoteResponse>;
