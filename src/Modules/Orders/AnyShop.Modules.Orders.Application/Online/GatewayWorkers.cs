using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Asks what became of a payment, because the message of the gateway can get lost.</summary>
internal sealed class GatewayPaymentWorker(IGatewayPayments gateway, OnlinePayments payments, TimeProvider clock) : IOutboxHandler
{
    /// <summary>Someone may still be typing a code when the time is over.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(15);

    /// <summary>How long to ask a gateway that does not answer.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromDays(1);

    public string Kind => GatewayWork.Payment;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (await gateway.AskAsync(subjectId, ct) is not { } news)
        {
            // Nothing to ask: it is paid, or the owner removed the keys. The first one stays as it is.
            await gateway.AbandonAsync(subjectId, "The keys were removed before the gateway confirmed anything. Look for this payment in its portal.", ct);
            return null;
        }

        await payments.RecordAsync(news, ct);
        if (news.Kind is GatewayNewsKind.Paid or GatewayNewsKind.Failed)
        {
            return null;
        }

        if (clock.GetUtcNow() > news.ExpiresAt + (news.Kind == GatewayNewsKind.Waiting ? Grace : Patience))
        {
            await gateway.AbandonAsync(subjectId, news.Detail ?? (news.Kind == GatewayNewsKind.Waiting
                ? "The customer did not finish the payment." : "The gateway gave no answer. Look for this payment in its portal."), ct);
            return null;
        }

        return TimeSpan.FromMinutes(Math.Min(30, 2 * attempt));
    }
}

/// <summary>Sends a refund to the gateway, and asks until it is clear what became of it (rule 6.7).</summary>
internal sealed class GatewayRefundWorker(IGatewayPayments gateway, OnlinePayments payments) : IOutboxHandler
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
