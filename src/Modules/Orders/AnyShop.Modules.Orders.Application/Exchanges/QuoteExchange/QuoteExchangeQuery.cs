using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Exchanges.QuoteExchange;

[Requires(Permission.TakeReturns)]
public sealed record QuoteExchangeQuery(
    Guid OrderId, List<ReturnLineInput>? ReturnedLines, List<SaleLine>? Lines, Discount? Discount, Guid? LocationId = null) : IQuery<ExchangeQuoteResponse>;

/// <param name="Difference">What the customer pays, or gets back if it is negative.</param>
public sealed record ExchangeQuoteResponse(decimal Returned, QuoteResponse Sale, decimal Difference);
