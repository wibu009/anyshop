using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

public sealed record QuoteSaleQuery(List<SaleLine>? Lines) : IQuery<QuoteResponse>;
