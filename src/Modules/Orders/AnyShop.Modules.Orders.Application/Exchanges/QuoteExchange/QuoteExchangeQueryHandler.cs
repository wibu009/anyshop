using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Exchanges.QuoteExchange;

internal sealed class QuoteExchangeQueryHandler(IReadDb db, ReturnDesk desk, IPayments payments, ICurrentAccess access, CounterSeller seller, Currency currency)
    : IQueryHandler<QuoteExchangeQuery, ExchangeQuoteResponse>
{
    public async Task<Result<ExchangeQuoteResponse>> HandleAsync(QuoteExchangeQuery query, CancellationToken ct)
    {
        if (await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == query.OrderId, ct) is not { } order || !access.Get().CanUse(order.LocationId))
        {
            return OrderErrors.NotFound;
        }

        var goodsReturn = await desk.PrepareAsync(order, Guid.Empty, ReturnLineInput.ToItems(query.ReturnedLines!), allowLate: true, "", ct);
        if (!goodsReturn.IsSuccess)
        {
            return goodsReturn.Error;
        }

        var lines = await seller.QuoteAsync(query.LocationId ?? order.LocationId, SaleContent.Create(query.Lines!, query.Discount, null) with { CustomerId = order.CustomerId, Exchanged = order }, ct);
        if (!lines.IsSuccess)
        {
            return lines.Error;
        }

        var sale = QuoteResponse.From(lines.Value, currency);
        var credit = Math.Min(goodsReturn.Value.Amount, sale.Total);
        return new ExchangeQuoteResponse(goodsReturn.Value.Amount, sale, sale.Total - goodsReturn.Value.Amount,
            (await payments.SplitRefundAsync(order.Id, goodsReturn.Value.Amount - credit, ct, credit)).GiftCards);
    }
}
