using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

/// <summary>The limit of the shop for all refunds of 24 hours, in cash, to bank accounts and through a gateway (rule 6.9).</summary>
internal sealed class DailyRefunds(IReadDb db, IUnitOfWork unitOfWork, IRefundLimit limit, TimeProvider clock)
{
    /// <summary>Must run before the payments of the order are locked.</summary>
    public async Task<Result> CheckAsync(decimal amount, CancellationToken ct)
    {
        if (await limit.GetAsync(ct) is not { } most)
        {
            return Result.Success;
        }

        // Two refunds at once must not both fit under the limit.
        await unitOfWork.LockAsync("daily-refunds", ct);
        var since = clock.GetUtcNow().AddDays(-1);
        // The waiting ones first: one that finishes in between then counts twice, and never not at all.
        var refunded = await db.Query<GatewayRefund>().Where(r => r.Status == GatewayRefundStatus.Waiting).SumAsync(r => r.Amount, ct)
            + await db.Query<Refund>().Where(r => r.Method != PaymentMethod.Exchange && r.CreatedAt > since).SumAsync(r => r.Amount, ct);
        return refunded + amount > most ? PaymentErrors.RefundOverDailyLimit(Math.Max(0, most - refunded)) : Result.Success;
    }
}
