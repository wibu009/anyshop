using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class DeliveryCash(
    IDeliverySettlementRepository settlements, ICashShiftRepository shifts, ICurrentAccess access, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor, IAuditLog audit,
    TimeProvider clock) : IDeliveryCash
{
    public async Task<IReadOnlyList<PaymentInfo>> GetOwedAsync(CancellationToken ct) =>
    [
        .. await db.Query<Payment>()
            .Where(p => p.Method == PaymentMethod.CashOnDelivery && !db.Query<SettledPayment>().Any(s => s.PaymentId == p.Id))
            .OrderBy(p => p.CreatedAt)
            .Select(p => new PaymentInfo(p.Id, p.OrderId, p.Method.ToString(), p.Amount, p.CashReceived, null, p.CreatedAt, p.Actor)).ToListAsync(ct),
        // What a marketplace paid back to a customer makes its next payout smaller.
        .. await db.Query<Refund>().Where(r => r.Method == PaymentMethod.CashOnDelivery && !db.Query<SettledRefund>().Any(s => s.RefundId == r.Id)).OrderBy(r => r.CreatedAt)
            .Select(r => new PaymentInfo(r.Id, r.OrderId, r.Method.ToString(), -r.Amount, null, null, r.CreatedAt, r.Actor)).ToListAsync(ct),
    ];

    public async Task<IReadOnlyList<SettlementInfo>> GetSettlementsAsync(CancellationToken ct) =>
        await db.Query<DeliverySettlement>().OrderByDescending(s => s.CreatedAt).Take(100)
            .Select(s => new SettlementInfo(s.Id, s.Expected, s.Received, s.Note, s.CreatedAt, s.Actor,
                db.Query<Payment>().Where(p => s.Payments.Any(x => x.PaymentId == p.Id)).Select(p => p.OrderId)
                    .Union(db.Query<Refund>().Where(r => s.Refunds.Any(x => x.RefundId == r.Id)).Select(r => r.OrderId)).ToList())).ToListAsync(ct);

    public async Task<bool> IsSavedAsync(Guid id, CancellationToken ct) => await settlements.FindAsync(id, ct) is not null;

    public async Task<Result<bool>> SettleAsync(
        Guid id, IReadOnlyCollection<Guid> paymentIds, decimal received, string? note, CancellationToken ct, Guid? cashShiftId = null)
    {
        var fingerprint = RequestFingerprint.Of(new { PaymentIds = paymentIds.Order(), received, note, cashShiftId });
        if (await settlements.FindAsync(id, ct) is { } existing)
        {
            return existing.Fingerprint == fingerprint ? false : RequestFingerprint.Reused;
        }

        await unitOfWork.LockAsync("delivery-settlement", ct);
        var owed = await settlements.GetOwedAsync(paymentIds, ct);
        var paidBack = await settlements.GetOwedRefundsAsync(paymentIds, ct);
        if (owed.Count + paidBack.Count != paymentIds.Count)
        {
            return PaymentErrors.AlreadySettled;
        }

        var expected = owed.Sum(p => p.Amount) - paidBack.Sum(r => r.Amount);
        if (expected < 0)
        {
            return PaymentErrors.PaidBackMore;
        }

        if (received != expected && note is null)
        {
            return PaymentErrors.DifferenceNeedsReason(expected);
        }

        if (cashShiftId is { } shiftId)
        {
            if (await shifts.KeepOpenAsync(shiftId, ct) is not { } shift || !access.Get().CanUse(shift.LocationId))
            {
                return CashShiftErrors.NotFound;
            }

            if (!shift.IsOpen)
            {
                return CashShiftErrors.Closed;
            }

            if (received > 0)
            {
                shifts.Add(CashMovement.Create(id, shiftId, CashMovementKind.Added, received, "Cash from deliveries", currentActor.Get(), fingerprint, clock.GetUtcNow()));
            }
        }

        // Money that a carrier paid out must not disappear without a trace.
        audit.Record(new AuditEvent("delivery_cash.settled", "DeliverySettlement", id.ToString(),
            $"Money of deliveries arrived: {DecimalText.Format(received)} for {owed.Count} payments of {DecimalText.Format(expected)}"));
        settlements.Add(DeliverySettlement.Create(id, owed, paidBack, received, note, currentActor.Get(), fingerprint, clock.GetUtcNow(), cashShiftId));
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
