using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;

internal sealed class QuoteSaleQueryHandler(CounterSeller seller, PointsDesk points, TabDesk tabs, Currency currency) : IQueryHandler<QuoteSaleQuery, QuoteResponse>
{
    public async Task<Result<QuoteResponse>> HandleAsync(QuoteSaleQuery query, CancellationToken ct)
    {
        var sale = SaleContent.Create(query.Lines!, query.Discount, null) with { Code = query.Code, CustomerId = query.CustomerId, Points = query.Points ?? 0, IsForTable = query.IsForTable };
        var filled = await tabs.FillInAsync(query.TabId, query.LocationId, sale, isForReal: false, ct);
        if (!filled.IsSuccess)
        {
            return filled.Error;
        }

        var lines = await seller.QuoteAsync(query.LocationId, filled.Value.Sale, ct);
        return lines.IsSuccess
            ? QuoteResponse.From(lines.Value, currency) with { EarnsPoints = query.CustomerId is null ? 0 : await points.GetEarnedAsync(lines.Value.Goods, ct) }
            : lines.Error;
    }
}
