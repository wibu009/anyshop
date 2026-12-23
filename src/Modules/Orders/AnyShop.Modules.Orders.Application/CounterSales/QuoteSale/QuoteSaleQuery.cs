using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

public sealed record QuoteSaleQuery(Guid LocationId, List<SaleLine>? Lines, Discount? Discount) : IQuery<QuoteResponse>;
