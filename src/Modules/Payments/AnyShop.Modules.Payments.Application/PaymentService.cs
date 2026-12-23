using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class PaymentService(
    IPaymentRepository payments, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock) : IPayments
{
    public async Task<OrderBalance> RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        payments.Add(Payment.Cash(orderId, amount, currentActor.Get(), clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(amount, Refunded: 0);
    }

    public async Task<Result<OrderBalance>> RefundCashAsync(Guid orderId, Guid? returnId, decimal amount, CancellationToken ct)
    {
        var account = await payments.LockAccountAsync(orderId, ct);
        var refund = account.RefundCash(returnId, amount, currentActor.Get(), clock.GetUtcNow());
        if (!refund.IsSuccess)
        {
            return refund.Error;
        }

        payments.Add(refund.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(account.Paid, account.Refunded + amount);
    }

    public async Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct) =>
        new(
            await db.Query<Payment>().Where(p => p.OrderId == orderId).OrderBy(p => p.Id)
                .Select(p => new PaymentInfo(p.Id, p.Method.ToString(), p.Amount, p.CreatedAt, p.Actor)).ToListAsync(ct),
            await db.Query<Refund>().Where(r => r.OrderId == orderId).OrderBy(r => r.Id)
                .Select(r => new RefundInfo(r.Id, r.ReturnId, r.Method.ToString(), r.Amount, r.CreatedAt, r.Actor)).ToListAsync(ct));
}
