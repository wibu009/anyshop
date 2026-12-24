using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// Records what a payment gateway confirmed, together with what it means for the order. It does not matter who asked:
/// the message of the gateway, the customer who came back, or the background work. The first one counts.
/// </summary>
internal sealed class OnlinePayments(IGatewayPayments gateway, IOrderRepository orders, OrderDebt debt, IUnitOfWork unitOfWork)
{
    /// <summary>The customer waits for the answers. The background work asks about the others.</summary>
    private const int MostQuestions = 3;

    /// <returns>True if money arrived that was not recorded before.</returns>
    public async Task<bool> RecordAsync(GatewayNews news, CancellationToken ct)
    {
        var recorded = await unitOfWork.InTransactionAsync<bool>($"gateway:{news.PaymentId}", async () =>
        {
            // The order comes first in the order of locks. The money counts even if the order is cancelled by now (rule 6.4).
            var order = news.OrderId is { } orderId ? await orders.LockAsync(orderId, ct) : null;
            var isNew = await gateway.RecordAsync(news, ct);
            if (isNew && order is not null)
            {
                await debt.UpdateAsync(order, ct);
            }

            return isNew;
        }, ct);
        return recorded.Value;
    }

    /// <summary>Asks the gateway about the newest tries without a result. It must run outside a transaction.</summary>
    public async Task CheckAsync(Guid orderId, CancellationToken ct)
    {
        foreach (var paymentId in (await gateway.GetOpenAsync(orderId, ct)).Take(MostQuestions))
        {
            if (await gateway.AskAsync(paymentId, ct) is { } news)
            {
                await RecordAsync(news, ct);
            }
        }
    }

    public async Task RecordRefundAsync(GatewayRefundInfo refund, GatewayRefundNews news, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<bool>($"gateway:{refund.PaymentId}", async () =>
        {
            var order = (await orders.LockAsync(refund.OrderId, ct))!;
            await gateway.RecordRefundAsync(refund.Id, news, ct);
            await debt.UpdateAsync(order, ct);
            return true;
        }, ct);
}
