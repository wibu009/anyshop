using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.Gateways;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Gateways;

internal sealed class GatewayPayments(
    GatewayAccounts accounts, IGatewayRepository repository, IPaymentRepository payments, DailyRefunds daily, IOutbox outbox, IReadDb db,
    IUnitOfWork unitOfWork, ICurrentAccess currentAccess, IAuditLog audit, Currency currency, TimeProvider clock) : IGatewayPayments
{
    /// <summary>By then, the message of the gateway has usually arrived, and nothing needs to be asked.</summary>
    private static readonly TimeSpan FirstQuestion = TimeSpan.FromMinutes(2);

    public async Task<string?> FindNameAsync(CancellationToken ct) =>
        await db.Query<GatewaySetup>().Where(s => s.IsEnabled).Select(s => s.Gateway).SingleOrDefaultAsync(ct) is { } key
            && accounts.Find(key) is { } gateway && gateway.Info.Currencies.Contains(currency.Code) ? gateway.Info.Name : null;

    public async Task<Result<Guid>> StartAsync(Guid orderId, decimal amount, DateTimeOffset expiresAt, CancellationToken ct) =>
        await repository.FindEnabledSetupAsync(ct) is { } setup ? await StartAsync(setup, orderId, amount, expiresAt, ct) : GatewayErrors.NotOffered;

    /// <param name="orderId">Null for a test.</param>
    public async Task<Guid> StartAsync(GatewaySetup setup, Guid? orderId, decimal amount, DateTimeOffset expiresAt, CancellationToken ct)
    {
        var payment = GatewayPayment.Start(setup.Id, orderId, amount, clock.GetUtcNow(), expiresAt);
        repository.Add(payment);
        outbox.Add(GatewayWork.Payment, payment.Id, clock.GetUtcNow() + FirstQuestion);
        await unitOfWork.SaveChangesAsync(ct);
        return payment.Id;
    }

    public async Task<Result<Uri>> OpenAsync(Guid paymentId, string text, Uri returnTo, string customerIp, CancellationToken ct)
    {
        var (gateway, account, payment) = await LoadAsync(paymentId, ct);
        return account is null ? GatewayErrors.SecretsGone
            : await gateway.StartAsync(account, new PaymentStart(payment.Id, payment.Amount, currency.Code, text, returnTo, customerIp, payment.StartedAt,
                payment.ExpiresAt), ct);
    }

    public async Task<GatewayNews?> ReadAsync(string gateway, IReadOnlyDictionary<string, string> message, CancellationToken ct)
    {
        // Older keys as well: a customer may have started to pay before they were replaced.
        foreach (var setup in accounts.Find(gateway) is null ? [] : await repository.GetSetupsWithSecretsAsync(gateway, ct))
        {
            if (accounts.Open(setup) is { } account && accounts.Find(gateway)!.ReadNotification(account, message) is { } notified)
            {
                // Signed, but for a payment that these keys never started.
                return await db.Query<GatewayPayment>().SingleOrDefaultAsync(p => p.Id == notified.Reference && p.SetupId == setup.Id, ct) is { } payment
                    ? ToNews(payment, notified.Answer)
                    : new GatewayNews(Guid.Empty, OrderId: null, GatewayNewsKind.Nothing, 0, null, null, default);
            }
        }

        return null;
    }

    public IReadOnlyDictionary<string, string>? ReplyTo(string gateway, GatewayMessageOutcome outcome) =>
        accounts.Find(gateway)?.Reply(outcome switch
        {
            GatewayMessageOutcome.Recorded => NotificationOutcome.Recorded,
            GatewayMessageOutcome.AlreadyKnown => NotificationOutcome.AlreadyKnown,
            GatewayMessageOutcome.NotFound => NotificationOutcome.NotFound,
            GatewayMessageOutcome.NotSigned => NotificationOutcome.NotSigned,
            _ => NotificationOutcome.TryAgain,
        });

    public async Task<GatewayNews?> AskAsync(Guid paymentId, CancellationToken ct)
    {
        var (gateway, account, payment) = await LoadAsync(paymentId, ct);
        return payment.Status == GatewayPaymentStatus.Paid || account is null
            ? null
            : ToNews(payment, await gateway.CheckAsync(account, new GatewayPaymentRef(payment.Id, payment.StartedAt), ct));
    }

    public async Task<IReadOnlyList<Guid>> GetOpenAsync(Guid orderId, CancellationToken ct) =>
        await db.Query<GatewayPayment>().Where(p => p.OrderId == orderId && p.Status == GatewayPaymentStatus.Open).Select(p => p.Id).ToListAsync(ct);

    public async Task<bool> RecordAsync(GatewayNews news, CancellationToken ct)
    {
        if (await repository.LockPaymentAsync(news.PaymentId, ct) is not { } payment)
        {
            return false;
        }

        var isNew = false;
        switch (news.Kind)
        {
            case GatewayNewsKind.Paid when news.Amount > 0:
                isNew = payment.Pay(news.Amount, news.Number, news.Detail);
                break;
            case GatewayNewsKind.Failed:
                payment.Fail(news.Detail);
                break;
            case GatewayNewsKind.Waiting when news.Detail is not null:
                payment.Note(news.Detail);
                break;
        }

        if (isNew && payment.OrderId is { } orderId)
        {
            payments.Add(Payment.Gateway(payment.Id, orderId, news.Amount, clock.GetUtcNow()));
        }
        else if (isNew)
        {
            (await repository.GetSetupAsync(payment.SetupId, ct)).PassTest(clock.GetUtcNow());
        }

        await unitOfWork.SaveChangesAsync(ct);
        return isNew;
    }

    public async Task AbandonAsync(Guid paymentId, string detail, CancellationToken ct)
    {
        (await repository.LockPaymentAsync(paymentId, ct))?.Abandon(detail);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<Result<bool>> RequestRefundAsync(Guid id, Guid paymentId, decimal amount, decimal owed, CancellationToken ct)
    {
        var access = currentAccess.Get();
        if (!access.Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (await db.Query<GatewayRefund>().SingleOrDefaultAsync(r => r.Id == id, ct) is { } existing)
        {
            return (existing.PaymentId, existing.Amount) == (paymentId, amount) ? false : RequestFingerprint.Reused;
        }

        // The limit of the shop comes before the payments in the order of locks.
        var withinLimit = await daily.CheckAsync(amount, ct);
        if (!withinLimit.IsSuccess)
        {
            return withinLimit.Error;
        }

        if (await repository.LockPaymentAsync(paymentId, ct) is not { Status: GatewayPaymentStatus.Paid, OrderId: { } orderId } payment)
        {
            return GatewayErrors.PaymentNotFound;
        }

        var refunds = await db.Query<GatewayRefund>().Where(r => r.OrderId == orderId && r.Status != GatewayRefundStatus.Refused).ToListAsync(ct);
        if (refunds.Any(r => r.PaymentId == paymentId && r.Status == GatewayRefundStatus.Waiting))
        {
            return GatewayErrors.OneAtATime;
        }

        if (refunds.Sum(r => r.Amount) + amount > access.MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.MaxRefund.Value);
        }

        var account = await payments.LockAccountAsync(orderId, ct);
        var most = Math.Min(payment.ReceivedAmount - refunds.Where(r => r.PaymentId == paymentId).Sum(r => r.Amount), Math.Min(owed, account.Paid - account.Refunded) - account.OnItsWay);
        if (amount > most)
        {
            return GatewayErrors.OverPayment(Math.Max(0, most));
        }

        repository.Add(GatewayRefund.Request(id, payment, amount, access.Actor, clock.GetUtcNow()));
        outbox.Add(GatewayWork.Refund, id);
        audit.Record(new AuditEvent("refund.requested", "Order", orderId.ToString(), $"Sent {DecimalText.Format(amount)} back through the payment gateway"));
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<GatewayRefundInfo?> FindRefundAsync(Guid id, CancellationToken ct) =>
        await db.Query<GatewayRefund>().SingleOrDefaultAsync(r => r.Id == id, ct) is { } refund ? ToInfo(refund) : null;

    public Task<Guid?> FindOrderAsync(Guid paymentId, CancellationToken ct) =>
        db.Query<GatewayPayment>().Where(p => p.Id == paymentId).Select(p => p.OrderId).SingleOrDefaultAsync(ct);

    public async Task<GatewayRefundNews> SendRefundAsync(Guid id, bool isFirstTry, CancellationToken ct)
    {
        var refund = await db.Query<GatewayRefund>().SingleAsync(r => r.Id == id, ct);
        var (gateway, account, payment) = await LoadAsync(refund.PaymentId, ct);
        if (account is null)
        {
            return new GatewayRefundNews(GatewayRefundNewsKind.Nothing, GatewayErrors.SecretsGone.Message);
        }

        var order = new RefundOrder(refund.Id, new GatewayPaymentRef(payment.Id, payment.StartedAt), payment.Number, payment.ReceivedAmount, refund.Amount,
            currency.Code, "Refund", refund.RequestedAt);
        // Only the very first try may send without asking, because nothing can have arrived before.
        var answer = isFirstTry ? new RefundAnswer(RefundState.NotReceived) : await gateway.CheckRefundAsync(account, order, ct);
        if (answer.State == RefundState.NotReceived)
        {
            answer = await gateway.RefundAsync(account, order, ct);
        }

        return new GatewayRefundNews(answer.State switch
        {
            RefundState.Done => GatewayRefundNewsKind.Done,
            RefundState.Refused => GatewayRefundNewsKind.Refused,
            RefundState.Waiting => GatewayRefundNewsKind.Waiting,
            _ => GatewayRefundNewsKind.Nothing,
        }, answer.Detail);
    }

    public async Task RecordRefundAsync(Guid id, GatewayRefundNews news, CancellationToken ct)
    {
        if (await repository.LockRefundAsync(id, ct) is not { Status: GatewayRefundStatus.Waiting } refund)
        {
            return;
        }

        if (news.Kind is GatewayRefundNewsKind.Done or GatewayRefundNewsKind.Refused)
        {
            await CloseAsync(refund, news.Kind == GatewayRefundNewsKind.Done, news.Detail, ct);
        }
        else if (news.Detail is not null)
        {
            refund.AskPerson(news.Detail);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<Result> DecideRefundAsync(Guid id, bool isPaidBack, CancellationToken ct)
    {
        if (!currentAccess.Get().Actor.IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (await repository.LockRefundAsync(id, ct) is not { } refund)
        {
            return GatewayErrors.RefundNotFound;
        }

        if (refund is not { Status: GatewayRefundStatus.Waiting, NeedsPerson: true })
        {
            return GatewayErrors.RefundClosed;
        }

        await CloseAsync(refund, isPaidBack, "A person looked it up at the gateway.", ct);
        audit.Record(new AuditEvent("refund.decided", "Order", refund.OrderId.ToString(),
            $"Said that a refund of {DecimalText.Format(refund.Amount)} through the gateway {(isPaidBack ? "was paid" : "was not paid")}"));
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<GatewayMoney> GetAsync(Guid orderId, CancellationToken ct)
    {
        var refunds = await db.Query<GatewayRefund>().Where(r => r.OrderId == orderId).OrderBy(r => r.RequestedAt).ToListAsync(ct);
        var tries = await db.Query<GatewayPayment>().Where(p => p.OrderId == orderId).OrderBy(p => p.StartedAt)
            .Join(db.Query<GatewaySetup>(), p => p.SetupId, s => s.Id, (p, s) => new { Payment = p, s.Gateway }).ToListAsync(ct);
        return new GatewayMoney(
            tries.ConvertAll(t => new GatewayPaymentInfo(t.Payment.Id, accounts.Find(t.Gateway)?.Info.Name ?? t.Gateway, t.Payment.Status.ToString(), t.Payment.Amount,
                t.Payment.ReceivedAmount, t.Payment.Number, t.Payment.Detail, t.Payment.StartedAt,
                t.Payment.ReceivedAmount - refunds.Where(r => r.PaymentId == t.Payment.Id && r.Status != GatewayRefundStatus.Refused).Sum(r => r.Amount))),
            refunds.ConvertAll(ToInfo));
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetWaitingRefundsAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken ct) =>
        await db.Query<GatewayRefund>().Where(r => orderIds.Contains(r.OrderId) && r.Status == GatewayRefundStatus.Waiting)
            .GroupBy(r => r.OrderId).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);

    private async Task CloseAsync(GatewayRefund refund, bool isDone, string? detail, CancellationToken ct)
    {
        if (!refund.Close(isDone, detail, clock.GetUtcNow()) || !isDone)
        {
            return;
        }

        // Saved first, so the account no longer counts the amount as on its way.
        await unitOfWork.SaveChangesAsync(ct);
        var account = await payments.LockAccountAsync(refund.OrderId, ct);
        var recorded = account.Refund(returnId: null, PaymentMethod.Gateway, refund.Amount, cashShiftId: null, refund.RequestedBy, clock.GetUtcNow(), refund.Id);
        payments.Add(recorded.IsSuccess ? recorded.Value : throw new InvalidOperationException($"The refund {refund.Id} is larger than what was paid."));
    }

    private async Task<(IPaymentGateway Gateway, GatewayAccount? Account, GatewayPayment Payment)> LoadAsync(Guid paymentId, CancellationToken ct)
    {
        var payment = await db.Query<GatewayPayment>().SingleAsync(p => p.Id == paymentId, ct);
        var setup = await db.Query<GatewaySetup>().SingleAsync(s => s.Id == payment.SetupId, ct);
        return (accounts.Find(setup.Gateway)!, accounts.Open(setup), payment);
    }

    private static GatewayNews ToNews(GatewayPayment payment, PaymentAnswer answer) => new(payment.Id, payment.OrderId, answer.State switch
    {
        PaymentState.Paid => GatewayNewsKind.Paid,
        PaymentState.Failed => GatewayNewsKind.Failed,
        PaymentState.Waiting => GatewayNewsKind.Waiting,
        _ => GatewayNewsKind.Nothing,
    }, answer.Amount, answer.Number, answer.Detail, payment.ExpiresAt);

    private static GatewayRefundInfo ToInfo(GatewayRefund r) =>
        new(r.Id, r.PaymentId, r.OrderId, r.Amount, r.Status.ToString(), r.NeedsPerson, r.Detail, r.RequestedAt, r.RequestedBy);
}
