using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

internal sealed class QuoteSaleQueryHandler(ICatalog catalog, Currency currency) : IQueryHandler<QuoteSaleQuery, QuoteResponse>
{
    public async Task<Result<QuoteResponse>> HandleAsync(QuoteSaleQuery query, CancellationToken ct)
    {
        var variants = await catalog.GetVariantsAsync([.. query.Lines!.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var lines = SaleLines.Price(query.Lines!, variants.Value, currency);
        return new QuoteResponse(currency.Code, lines.Sum(l => l.LineTotal),
            [.. lines.Select(l => new QuoteLineResponse(l.VariantId, l.Quantity, l.UnitPrice, l.LineTotal))]);
    }
}
