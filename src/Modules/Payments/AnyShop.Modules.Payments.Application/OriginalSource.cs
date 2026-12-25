using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Payments.Application.GiftCards;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

/// <summary>Money that came in through a gateway or a gift card goes back there (rule 6.6).</summary>
internal sealed class OriginalSource(IReadDb db, GiftCardDesk giftCards, ICurrentAccess access)
{
    /// <summary>What can be paid back in cash.</summary>
    public Task<decimal> GetCashAsync(Guid orderId, OrderAccount account, CancellationToken ct) => GetAsync(orderId, account, afterRefusal: false, ct);

    /// <summary>What can go to a bank account. A second person approves it, so it is also the way out when the gateway refused.</summary>
    public Task<decimal> GetTransferAsync(Guid orderId, OrderAccount account, CancellationToken ct) => GetAsync(orderId, account, afterRefusal: true, ct);

    /// <summary>
    /// What only somebody else can pay back in cash: transfers that this person recorded at the counter. Otherwise, one
    /// person alone could write down a transfer that never came, take the goods back and keep the cash. People who may
    /// confirm or approve payments are trusted with it.
    /// </summary>
    public async Task<decimal> GetOwnTransfersAsync(Guid orderId, CancellationToken ct)
    {
        var current = access.Get();
        if (current.Has(Permission.ConfirmPayments) || current.Has(Permission.ApproveRefunds))
        {
            return 0;
        }

        var most = decimal.MaxValue;
        var sum = 0m;
        for (Guid? id = orderId; id is { } next && most > 0;)
        {
            var paid = await db.Query<Payment>().Where(p => p.OrderId == next).ToListAsync(ct);
            var sentBack = await db.Query<Refund>().Where(r => r.OrderId == next && r.Method == PaymentMethod.BankTransfer).SumAsync(r => r.Amount, ct);
            var own = Math.Max(0, paid.Where(p => p.Method == PaymentMethod.BankTransfer && p.Actor.Id == current.Actor.Id).Sum(p => p.Amount) - (next == orderId ? sentBack : 0));
            sum += Math.Min(most, own);
            // Goods from another order paid for a part of this one. An exchange gives its ID to the return and to the new order.
            most = Math.Min(most, paid.Where(p => p.Method == PaymentMethod.Exchange).Sum(p => p.Amount));
            id = most == 0 ? null : await db.Query<Refund>().Where(r => r.ReturnId == next && r.Method == PaymentMethod.Exchange).Select(r => (Guid?)r.OrderId).FirstOrDefaultAsync(ct);
        }

        return sum;
    }

    private async Task<decimal> GetAsync(Guid orderId, OrderAccount account, bool afterRefusal, CancellationToken ct)
    {
        var paid = await db.Query<GatewayPayment>().Where(p => p.OrderId == orderId && p.Status == GatewayPaymentStatus.Paid).ToListAsync(ct);
        var refunds = await db.Query<GatewayRefund>().Where(r => r.OrderId == orderId).ToListAsync(ct);
        var bound = paid
            .Where(p => !afterRefusal || !refunds.Any(r => r.PaymentId == p.Id && r.Status == GatewayRefundStatus.Refused))
            .Sum(p => p.ReceivedAmount - refunds.Where(r => r.PaymentId == p.Id && r.Status != GatewayRefundStatus.Refused).Sum(r => r.Amount));
        // The same for gift cards, also after an exchange.
        return Math.Max(0, account.Left - bound - (await giftCards.GetBoundAsync(orderId, ct)).Sum(c => c.Amount));
    }
}
