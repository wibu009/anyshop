using AnyShop.Common.Application.Data;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

/// <summary>Money that came in through a gateway goes back there (rule 6.6).</summary>
internal sealed class OriginalSource(IReadDb db)
{
    /// <summary>What can be paid back in cash.</summary>
    public Task<decimal> GetCashAsync(Guid orderId, OrderAccount account, CancellationToken ct) => GetAsync(orderId, account, afterRefusal: false, ct);

    /// <summary>What can go to a bank account. A second person approves it, so it is also the way out when the gateway refused.</summary>
    public Task<decimal> GetTransferAsync(Guid orderId, OrderAccount account, CancellationToken ct) => GetAsync(orderId, account, afterRefusal: true, ct);

    private async Task<decimal> GetAsync(Guid orderId, OrderAccount account, bool afterRefusal, CancellationToken ct)
    {
        var paid = await db.Query<GatewayPayment>().Where(p => p.OrderId == orderId && p.Status == GatewayPaymentStatus.Paid).ToListAsync(ct);
        var refunds = await db.Query<GatewayRefund>().Where(r => r.OrderId == orderId).ToListAsync(ct);
        var bound = paid
            .Where(p => !afterRefusal || !refunds.Any(r => r.PaymentId == p.Id && r.Status == GatewayRefundStatus.Refused))
            .Sum(p => p.ReceivedAmount - refunds.Where(r => r.PaymentId == p.Id && r.Status != GatewayRefundStatus.Refused).Sum(r => r.Amount));
        return Math.Max(0, account.Left - bound);
    }
}
