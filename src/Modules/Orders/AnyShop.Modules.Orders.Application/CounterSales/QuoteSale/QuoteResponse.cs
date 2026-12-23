namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

public sealed record QuoteResponse(string Currency, decimal Total, IReadOnlyList<QuoteLineResponse> Lines);

public sealed record QuoteLineResponse(Guid VariantId, decimal Quantity, decimal UnitPrice, decimal LineTotal);
