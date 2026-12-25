using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Application.Tables;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Tables;

namespace AnyShop.Modules.Orders.Application.Online;

internal sealed class OrderWorker(IOnlineOrderRepository online, IOrderRepository orders, OnlineDesk desk, IUnitOfWork unitOfWork, ITemporaryNotes notes, ITableRepository tables, TimeProvider clock)
    : IOrderWorker
{
    public Task<IReadOnlyList<Guid>> GetExpiredAsync(CancellationToken ct) => online.GetExpiredIdsAsync(clock.GetUtcNow(), ct);

    public Task ForgetPositionsAsync(CancellationToken ct) => notes.ClearExpiredAsync(ct);

    public Task ForgetGuestRequestsAsync(CancellationToken ct) => tables.ForgetRequestsAsync(clock.GetUtcNow() - TableDesk.Remembered, ct);

    public Task ExpireAsync(Guid orderId, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<bool>($"expire:{orderId}", async () =>
        {
            var now = clock.GetUtcNow();
            // Checked again under the lock: the money may have arrived at the last moment, or a person kept the order.
            if (await orders.LockAsync(orderId, ct) is { Status: OrderStatus.Confirmed } order && (order.PayBefore < now || order.ConfirmBefore < now))
            {
                await desk.CancelAsync(order, order.PayBefore is null ? "The shop could not confirm the order in time." : "The payment did not arrive in time.", ct);
            }

            return true;
        }, ct);
}
