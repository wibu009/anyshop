using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOwedSales;

/// <summary>Counter sales whose customers still wait for a refund to their bank account. Online orders have their own list of work.</summary>
[Requires(Permission.ConfirmPayments, Permission.ApproveRefunds)]
public sealed record GetOwedSalesQuery : IQuery<IReadOnlyList<OwedSale>>;

/// <param name="IsRefundWaiting">Somebody asked for the refund, and it is not approved yet.</param>
public sealed record OwedSale(Guid Id, string Number, string Currency, decimal Owed, DateTimeOffset CreatedAt, bool IsRefundWaiting);

internal sealed class GetOwedSalesQueryHandler(IReadDb db, ITransferRefunds refunds, ICurrentAccess access) : IQueryHandler<GetOwedSalesQuery, IReadOnlyList<OwedSale>>
{
    public async Task<Result<IReadOnlyList<OwedSale>>> HandleAsync(GetOwedSalesQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var waiting = (await refunds.GetAsync(orderId: null, ct)).Select(r => r.OrderId).ToHashSet();
        return await db.Query<Order>()
            .Where(o => o.Channel == OrderChannel.Counter && (o.Owed > 0 || waiting.Contains(o.Id)) && (locationIds == null || locationIds.Contains(o.LocationId)))
            .OrderBy(o => o.CreatedAt).Take(200)
            .Select(o => new OwedSale(o.Id, o.Number, o.Currency, o.Owed, o.CreatedAt, waiting.Contains(o.Id))).ToListAsync(ct);
    }
}
