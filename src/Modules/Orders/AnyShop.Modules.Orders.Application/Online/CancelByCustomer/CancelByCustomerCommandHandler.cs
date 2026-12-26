using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.CancelByCustomer;

internal sealed class CancelByCustomerCommandHandler(IReadDb db, IOrderRepository orders, OnlineDesk desk, IPayments payments)
    : ICommandHandler<CancelByCustomerCommand, string>
{
    public async Task<Result<string>> HandleAsync(CancelByCustomerCommand command, CancellationToken ct)
    {
        var hash = TrackingToken.IsValid(command.Token) ? TrackingToken.Hash(command.Token!) : "";
        var id = await db.Query<Order>().Where(o => o.TrackingHash == hash || o.AccountTrackingHashes.Contains(hash)).Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);
        if (hash.Length == 0 || id is null || await orders.LockAsync(id.Value, ct) is not { } order)
        {
            return WebShopErrors.TrackingNotFound;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return order.Number;
        }

        if (!TrackOrderQueryHandler.CanCancel(order, (await payments.GetBalanceAsync(order.Id, ct)).Paid))
        {
            return WebShopErrors.CannotCancel;
        }

        var cancelled = await desk.CancelAsync(order, "The customer cancelled it.", ct);
        return cancelled.IsSuccess ? order.Number : cancelled.Error;
    }
}
