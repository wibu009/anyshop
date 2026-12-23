using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class DeliveryCash(
    IDeliverySettlementRepository settlements, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock) : IDeliveryCash
{
    public async Task<IReadOnlyList<PaymentInfo>> GetOwedAsync(CancellationToken ct) =>
        await db.Query<Payment>()
            .Where(p => p.Method == PaymentMethod.CashOnDelivery && !db.Query<SettledPayment>().Any(s => s.PaymentId == p.Id))
            .OrderBy(p => p.CreatedAt)
            .Select(p => new PaymentInfo(p.Id, p.OrderId, p.Method.ToString(), p.Amount, p.CashReceived, p.Reference, p.CreatedAt, p.Actor)).ToListAsync(ct);

    public async Task<bool> IsSavedAsync(Guid id, CancellationToken ct) => await settlements.FindAsync(id, ct) is not null;

    public async Task<Result<bool>> SettleAsync(
        Guid id, IReadOnlyCollection<Guid> paymentIds, decimal received, string? note, CancellationToken ct)
    {
        var fingerprint = RequestFingerprint.Of(new { PaymentIds = paymentIds.Order(), received, note });
        if (await settlements.FindAsync(id, ct) is { } existing)
        {
            return existing.Fingerprint == fingerprint ? false : RequestFingerprint.Reused;
        }

        await unitOfWork.LockAsync("delivery-settlement", ct);
        var owed = await settlements.GetOwedAsync(paymentIds, ct);
        if (owed.Count != paymentIds.Count)
        {
            return PaymentErrors.AlreadySettled;
        }

        settlements.Add(DeliverySettlement.Create(id, owed, received, note, currentActor.Get(), fingerprint, clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
