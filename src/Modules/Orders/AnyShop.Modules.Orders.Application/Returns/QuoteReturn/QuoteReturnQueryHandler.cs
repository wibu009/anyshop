using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Returns.QuoteReturn;

internal sealed class QuoteReturnQueryHandler(IReadDb db, ReturnDesk desk, ICurrentAccess access) : IQueryHandler<QuoteReturnQuery, ReturnQuoteResponse>
{
    public async Task<Result<ReturnQuoteResponse>> HandleAsync(QuoteReturnQuery query, CancellationToken ct)
    {
        if (await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == query.OrderId, ct) is not { } order || !access.Get().CanUse(order.LocationId))
        {
            return OrderErrors.NotFound;
        }

        var goodsReturn = await desk.PrepareAsync(order, Guid.Empty, ReturnLineInput.ToItems(query.Lines!), allowLate: true, "", ct);
        if (!goodsReturn.IsSuccess)
        {
            return goodsReturn.Error;
        }

        var refund = await desk.GetRefundAsync(order, goodsReturn.Value, ct);
        return new ReturnQuoteResponse(order.Currency, refund, Math.Min(order.Due, goodsReturn.Value.Amount - refund));
    }
}
