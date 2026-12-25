using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Asks what became of a payment, because the message of the gateway can get lost.</summary>
internal sealed partial class GatewayPaymentWorker(IGatewayPayments gateway, OnlinePayments payments, TimeProvider clock, ILogger<GatewayPaymentWorker> logger) : IOutboxHandler
{
    /// <summary>Someone may still be typing a code when the time is over.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(15);

    /// <summary>How long to ask a gateway that does not answer.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromDays(1);

    /// <summary>How long to ask about money that the gateway keeps back. Clearing a suspicion of fraud can take weeks.</summary>
    private static readonly TimeSpan PatienceForMoney = TimeSpan.FromDays(30);

    public string Kind => GatewayWork.Payment;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await gateway.AskAsync(subjectId, ct) is not { } news)
        {
            return null;
        }

        switch (news.Kind)
        {
            case GatewayNewsKind.KeysRemoved:
                await gateway.AbandonAsync(subjectId, "The keys were removed before the gateway confirmed anything. Look for this payment in its portal.", ct);
                return null;
            case GatewayNewsKind.KeysUnreadable:
                // Never give up here: with the right key, the shop can ask again.
                LogUnreadable(subjectId);
                return TimeSpan.FromMinutes(30);
        }

        await payments.RecordAsync(news, ct);
        if (news.Kind is GatewayNewsKind.Paid or GatewayNewsKind.Failed)
        {
            return null;
        }

        var patience = news.Kind switch { GatewayNewsKind.Waiting => Grace, GatewayNewsKind.Held => PatienceForMoney, _ => Patience };
        if (clock.GetUtcNow() > news.ExpiresAt + patience)
        {
            await gateway.AbandonAsync(subjectId, news.Detail ?? (news.Kind == GatewayNewsKind.Waiting
                ? "The customer did not finish the payment." : "The gateway gave no answer. Look for this payment in its portal."), ct);
            return null;
        }

        return news.Kind == GatewayNewsKind.Held ? TimeSpan.FromHours(3) : TimeSpan.FromMinutes(Math.Min(30, 2 * attempt));
    }

    [LoggerMessage(LogLevel.Error, "The keys for the payment {PaymentId} cannot be opened. Check Secrets:Key")]
    private partial void LogUnreadable(Guid paymentId);
}

/// <summary>While the owner has stopped the shop, no money leaves, also if somebody approved it before.</summary>
internal sealed class RefundGate(IEmergency emergency) : IOutboxGate
{
    public string Kind => GatewayWork.Refund;

    public bool IsOpen => !emergency.WasStopped;
}

/// <summary>Sends a refund to the gateway, and asks until it is clear what became of it (rule 6.7).</summary>
internal sealed class GatewayRefundWorker(IGatewayPayments gateway, OnlinePayments payments, IEmergency emergency) : IOutboxHandler
{
    private const int TriesWithoutAnswer = 8;

    /// <summary>Several days. Banks can take that long.</summary>
    private const int MostTries = 60;

    public string Kind => GatewayWork.Refund;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await gateway.FindRefundAsync(subjectId, ct) is not { Status: "Waiting" } refund)
        {
            return null;
        }

        // The gate knows it a few seconds late. This try counts, so the next one asks the gateway first, which does no harm.
        if (await emergency.IsStoppedAsync(ct))
        {
            return TimeSpan.FromMinutes(1);
        }

        var news = await gateway.SendRefundAsync(refund.Id, isFirstTry: attempt == 1, ct);
        var isStuck = attempt >= MostTries || (news.Kind == GatewayRefundNewsKind.Nothing && attempt >= TriesWithoutAnswer);
        if (isStuck && news.Detail is null)
        {
            news = news with { Detail = "The gateway gives no clear answer. Look in its portal whether the money went back." };
        }

        await payments.RecordRefundAsync(refund, news, ct);
        return news.Kind is GatewayRefundNewsKind.Done or GatewayRefundNewsKind.Refused || attempt >= MostTries
            ? null
            : attempt switch { 1 => TimeSpan.FromMinutes(1), < 5 => TimeSpan.FromMinutes(5), < 10 => TimeSpan.FromMinutes(30), _ => TimeSpan.FromHours(3) };
    }
}
