using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

internal sealed class QuoteSaleQueryHandler(CounterSeller seller, Currency currency) : IQueryHandler<QuoteSaleQuery, QuoteResponse>
{
    public async Task<Result<QuoteResponse>> HandleAsync(QuoteSaleQuery query, CancellationToken ct)
    {
        var lines = await seller.QuoteAsync(query.LocationId, SaleContent.Create(query.Lines!, query.Discount, null), ct);
        return lines.IsSuccess ? QuoteResponse.From(lines.Value, currency) : lines.Error;
    }
}
