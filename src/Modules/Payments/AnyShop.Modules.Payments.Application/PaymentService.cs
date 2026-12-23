using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class PaymentService(
    IPaymentRepository payments, ICashShiftRepository shifts, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    ICurrentAccess access, IRefundLimit dailyLimit, TimeProvider clock) : IPayments
{
    public async Task<Result<OrderBalance>> RecordSaleAsync(SalePayment payment, CancellationToken ct)
    {
        if (payment.CashReceived < payment.Cash)
        {
            return PaymentErrors.CashReceivedTooSmall(payment.Cash);
        }

        var (actor, now) = (currentActor.Get(), clock.GetUtcNow());
        if (payment.ExchangeCredit > 0)
        {
            payments.Add(Payment.Exchange(payment.OrderId, payment.ExchangeCredit, actor, now));
        }

        if (payment.Cash > 0)
        {
            var shift = await FindShiftAsync(payment.LocationId, payment.CashShiftId, shifts.KeepOpenAsync, ct);
            if (!shift.IsSuccess)
            {
                return shift.Error;
            }

            payments.Add(Payment.Cash(payment.OrderId, payment.Cash, payment.CashReceived, shift.Value.Id, actor, now));
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(payment.Cash + payment.ExchangeCredit, Refunded: 0);
    }

    public async Task<Result<OrderBalance>> RefundAsync(ReturnRefund refund, CancellationToken ct)
    {
        CashShift? shift = null;
        if (refund.Cash > 0)
        {
            var found = await FindShiftAsync(refund.LocationId, refund.CashShiftId, shifts.LockAsync, ct);
            if (!found.IsSuccess)
            {
                return found.Error;
            }

            shift = found.Value;
            var expected = (await shifts.GetCashFlowAsync(shift, ct)).Expected;
            if (expected < refund.Cash)
            {
                return CashShiftErrors.NotEnoughCash(expected);
            }
        }

        if (refund.Cash > 0 && await dailyLimit.GetAsync(ct) is { } limit)
        {
            // Two refunds at once must not both fit under the limit.
            await unitOfWork.LockAsync("daily-refunds", ct);
            var since = clock.GetUtcNow().AddDays(-1);
            var refunded = await db.Query<Refund>().Where(r => r.Method == PaymentMethod.Cash && r.CreatedAt > since).SumAsync(r => r.Amount, ct);
            if (refunded + refund.Cash > limit)
            {
                return PaymentErrors.RefundOverDailyLimit(Math.Max(0, limit - refunded));
            }
        }

        var account = await payments.LockAccountAsync(refund.OrderId, ct);
        // All refunds of the order count together, so splitting a return does not get around the limit.
        if (refund.Cash > 0 && account.RefundedIn(PaymentMethod.Cash) + refund.Cash > access.Get().MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.Get().MaxRefund!.Value);
        }

        foreach (var (method, amount) in new[] { (PaymentMethod.Exchange, refund.ExchangeCredit), (PaymentMethod.Cash, refund.Cash) })
        {
            if (amount == 0)
            {
                continue;
            }

            var part = account.Refund(refund.ReturnId, method, amount,
                method == PaymentMethod.Cash ? shift!.Id : null, currentActor.Get(), clock.GetUtcNow());
            if (!part.IsSuccess)
            {
                return part.Error;
            }

            payments.Add(part.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(account.Paid, account.Refunded);
    }

    public async Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct) =>
        new(
            await db.Query<Payment>().Where(p => p.OrderId == orderId).OrderBy(p => p.Id)
                .Select(p => new PaymentInfo(p.Id, p.Method.ToString(), p.Amount, p.CashReceived, p.CreatedAt, p.Actor)).ToListAsync(ct),
            await db.Query<Refund>().Where(r => r.OrderId == orderId).OrderBy(r => r.Id)
                .Select(r => new RefundInfo(r.Id, r.ReturnId, r.Method.ToString(), r.Amount, r.CreatedAt, r.Actor)).ToListAsync(ct));

    /// <param name="lockShift">Checks the shift again after it was locked, because it may have been closed in between.</param>
    private async Task<Result<CashShift>> FindShiftAsync(
        Guid locationId, Guid? chosenId, Func<Guid, CancellationToken, Task<CashShift?>> lockShift, CancellationToken ct)
    {
        if (chosenId is not { } id)
        {
            var open = await shifts.GetOpenIdsAsync(locationId, ct);
            if (open.Count != 1)
            {
                return open.Count == 0 ? CashShiftErrors.NoneOpen : CashShiftErrors.SeveralOpen;
            }

            id = open[0];
        }

        return await lockShift(id, ct) is not { } shift || shift.LocationId != locationId ? CashShiftErrors.NotFound
            : shift.IsOpen ? shift
            : CashShiftErrors.Closed;
    }
}
