using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class TransferRefunds(
    ITransferRefundRepository requests, IPaymentRepository payments, DailyRefunds daily, OriginalSource source, IColleagues colleagues, IReadDb db, IUnitOfWork unitOfWork,
    ICurrentAccess currentAccess, IAuditLog audit, TimeProvider clock) : ITransferRefunds
{
    private static readonly ConfirmedAttribute FreshPasskey = new() { PasskeyOnly = true };

    public async Task<Result<bool>> RequestAsync(
        Guid id, Guid orderId, decimal amount, string destination, decimal owed, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is { } existing)
        {
            return (existing.OrderId, existing.Amount, existing.Destination) == (orderId, amount, destination)
                ? false
                : RequestFingerprint.Reused;
        }

        var waiting = (await requests.GetByOrderAsync(orderId, ct)).Where(r => r.Status == RefundRequestStatus.Waiting).Sum(r => r.Amount)
            + await db.Query<GatewayRefund>().Where(r => r.OrderId == orderId && r.Status == GatewayRefundStatus.Waiting).SumAsync(r => r.Amount, ct);
        if (amount > owed - waiting)
        {
            return PaymentErrors.RefundOverOwed(Math.Max(0, owed - waiting));
        }

        var most = await source.GetTransferAsync(orderId, await payments.LockAccountAsync(orderId, ct), ct);
        if (amount > most)
        {
            return PaymentErrors.OriginalSource(most);
        }

        var request = RefundRequest.Create(id, orderId, amount, destination, currentAccess.Get().Actor, clock.GetUtcNow());
        requests.Add(request);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<RefundRequestInfo?> FindAsync(Guid id, CancellationToken ct) =>
        await requests.FindAsync(id, ct) is { } request ? ToInfo(request) : null;

    public async Task<Result<OrderBalance>> ApproveAsync(Guid id, decimal owed, CancellationToken ct)
    {
        var access = currentAccess.Get();
        if (await requests.FindAsync(id, ct) is not { } request)
        {
            return PaymentErrors.RefundRequestNotFound;
        }

        if (request.Destination.Length == 0)
        {
            return PaymentErrors.RefundWithoutDestination;
        }

        if (!access.Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (request.RequestedBy.Id == access.Actor.Id)
        {
            if (await colleagues.CanApproveRefundsAsync(access.Actor.Id, ct))
            {
                return PaymentErrors.SecondPersonNeeded;
            }

            if (FreshPasskey.Check(access, clock.GetUtcNow()) is { } error)
            {
                return error;
            }
        }

        var decided = request.Decide(isApproved: true, access.Actor, clock.GetUtcNow());
        if (!decided.IsSuccess)
        {
            return decided.Error;
        }

        var withinLimit = await daily.CheckAsync(request.Amount, ct);
        if (!withinLimit.IsSuccess)
        {
            return withinLimit.Error;
        }

        var account = await payments.LockAccountAsync(request.OrderId, ct);
        // The debt may have been paid in another way since somebody asked.
        if (request.Amount > owed - account.OnItsWay)
        {
            return PaymentErrors.RefundOverOwed(Math.Max(0, owed - account.OnItsWay));
        }

        if (await source.GetTransferAsync(request.OrderId, account, ct) is var most && request.Amount > most)
        {
            return PaymentErrors.OriginalSource(most);
        }

        // All refunds of the order count together, so splitting one does not get around the limit.
        if (account.RefundedIn(PaymentMethod.BankTransfer) + request.Amount > access.MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.MaxRefund.Value);
        }

        var refund = account.Refund(returnId: null, PaymentMethod.BankTransfer, request.Amount, cashShiftId: null, access.Actor, clock.GetUtcNow(), request.Id);
        if (!refund.IsSuccess)
        {
            return refund.Error;
        }

        payments.Add(refund.Value);
        audit.Record(new AuditEvent("refund.approved", "Order", request.OrderId.ToString(),
            $"Approved a refund of {DecimalText.Format(request.Amount)} to {request.ShortDestination}"));
        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(account.Paid, account.Refunded);
    }

    public async Task<Result> RejectAsync(Guid id, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is not { } request)
        {
            return PaymentErrors.RefundRequestNotFound;
        }

        var decided = request.Decide(isApproved: false, currentAccess.Get().Actor, clock.GetUtcNow());
        if (decided.IsSuccess)
        {
            audit.Record(new AuditEvent("refund.rejected", "Order", request.OrderId.ToString(),
                $"Rejected a refund of {DecimalText.Format(request.Amount)} to {request.ShortDestination}"));
        }

        await unitOfWork.SaveChangesAsync(ct);
        return decided;
    }

    public async Task<IReadOnlyList<RefundRequestInfo>> GetAsync(Guid? orderId, CancellationToken ct) =>
        [.. (await db.Query<RefundRequest>()
            .Where(r => orderId == null ? r.Status == RefundRequestStatus.Waiting : r.OrderId == orderId)
            .OrderBy(r => r.RequestedAt).Take(200).ToListAsync(ct)).Select(ToInfo)];

    public async Task ForgetCustomerAsync(Guid orderId, CancellationToken ct)
    {
        foreach (var request in await requests.GetByOrderAsync(orderId, ct))
        {
            request.ForgetDestination();
        }

        await payments.ForgetReferencesAsync(orderId, ct);
    }

    private static RefundRequestInfo ToInfo(RefundRequest r) =>
        new(r.Id, r.OrderId, r.Amount, r.Destination, r.Status.ToString(), r.RequestedAt, r.RequestedBy, r.DecidedAt, r.DecidedBy);
}
