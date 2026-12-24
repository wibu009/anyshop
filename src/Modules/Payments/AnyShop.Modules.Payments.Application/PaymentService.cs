using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class PaymentService(
    IPaymentRepository payments, ICashShiftRepository shifts, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    ICurrentAccess access, DailyRefunds daily, OriginalSource source, TimeProvider clock) : IPayments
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
        return await GetBalanceAsync(payment.OrderId, ct);
    }

    public async Task<OfflineCash> RecordOfflineSaleAsync(
        Guid orderId, Guid locationId, decimal cash, decimal? cashReceived, Guid? cashShiftId, DateTimeOffset paidAt, CancellationToken ct)
    {
        var shift = cashShiftId is { } id ? await shifts.KeepOpenAsync(id, ct) : null;
        var kind = shift is null || shift.LocationId != locationId || shift.ClosedAt < paidAt ? OfflineCash.NoShift
            : shift.IsOpen ? OfflineCash.InShift
            : OfflineCash.ShiftClosed;
        payments.Add(Payment.Cash(orderId, cash, cashReceived, kind == OfflineCash.InShift ? shift!.Id : null, currentActor.Get(), paidAt,
            countedInShiftId: kind == OfflineCash.ShiftClosed ? shift!.Id : null));
        await unitOfWork.SaveChangesAsync(ct);
        return kind;
    }

    public async Task<Result<OrderBalance>> RecordTransferAsync(Guid id, Guid orderId, decimal amount, string? reference, CancellationToken ct)
    {
        if (await payments.FindAsync(id, ct) is not { } existing)
        {
            payments.Add(Payment.Transfer(id, orderId, amount, currentActor.Get(), clock.GetUtcNow()));
            if (reference is not null)
            {
                payments.Add(new TransferReference(id, reference));
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
        else if ((existing.OrderId, existing.Method, existing.Amount, (await payments.FindReferenceAsync(id, ct))?.Text)
            != (orderId, PaymentMethod.BankTransfer, amount, reference))
        {
            return RequestFingerprint.Reused;
        }

        return await GetBalanceAsync(orderId, ct);
    }

    public async Task<OrderBalance> RecordCashOnDeliveryAsync(Guid orderId, decimal amount, CancellationToken ct)
    {
        payments.Add(Payment.CashOnDelivery(orderId, amount, currentActor.Get(), clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        return await GetBalanceAsync(orderId, ct);
    }

    public async Task<OrderBalance> GetBalanceAsync(Guid orderId, CancellationToken ct) =>
        new(await db.Query<Payment>().Where(p => p.OrderId == orderId).SumAsync(p => p.Amount, ct),
            await db.Query<Refund>().Where(r => r.OrderId == orderId).SumAsync(r => r.Amount, ct));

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

        if (refund.Cash > 0)
        {
            var withinLimit = await daily.CheckAsync(refund.Cash, ct);
            if (!withinLimit.IsSuccess)
            {
                return withinLimit.Error;
            }
        }

        var account = await payments.LockAccountAsync(refund.OrderId, ct);
        // All refunds of the order count together, so splitting a return does not get around the limit.
        if (refund.Cash > 0 && account.RefundedIn(PaymentMethod.Cash) + refund.Cash > access.Get().MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.Get().MaxRefund!.Value);
        }

        // What the customer takes other goods for is not paid out, but it uses up the same money.
        var most = Math.Max(0, await source.GetCashAsync(refund.OrderId, account, ct) - refund.ExchangeCredit);
        if (refund.Cash > most && refund.Cash + refund.ExchangeCredit <= account.Left)
        {
            return PaymentErrors.OriginalSource(most);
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
                .Select(p => new PaymentInfo(p.Id, p.OrderId, p.Method.ToString(), p.Amount, p.CashReceived,
                    db.Query<TransferReference>().Where(r => r.PaymentId == p.Id).Select(r => r.Text).SingleOrDefault()
                        ?? db.Query<GatewayPayment>().Where(g => g.Id == p.Id).Select(g => g.Number).SingleOrDefault(), p.CreatedAt, p.Actor)).ToListAsync(ct),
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
