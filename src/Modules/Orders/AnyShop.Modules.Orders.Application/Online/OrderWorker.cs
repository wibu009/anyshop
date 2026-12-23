using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online;

internal sealed class OrderWorker(IOnlineOrderRepository online, IOrderRepository orders, OnlineDesk desk, IUnitOfWork unitOfWork, TimeProvider clock)
    : IOrderWorker
{
    public async Task ExpireOrdersAsync(CancellationToken ct)
    {
        foreach (var id in await online.GetExpiredIdsAsync(clock.GetUtcNow(), ct))
        {
            await unitOfWork.InTransactionAsync<bool>($"expire:{id}", async () =>
            {
                // Checked again under the lock: the money may have arrived at the last moment.
                if (await orders.LockAsync(id, ct) is { Status: OrderStatus.Confirmed } order && order.PayBefore < clock.GetUtcNow())
                {
                    await desk.CancelAsync(order, "The payment did not arrive in time.", ct);
                }

                return true;
            }, ct);
        }
    }
}
