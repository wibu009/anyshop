using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Security.GetSecurity;

[OwnerOnly]
public sealed record GetSecurityQuery : IQuery<SecurityResponse>;

/// <param name="CanSendMessages">False if the server has no mail settings. Then the owner only sees messages in the shop.</param>
/// <param name="HasStarted">After the first sale, sensitive changes wait 24 hours.</param>
public sealed record SecurityResponse(
    decimal? DailyRefundLimit, string? NotificationEmail, bool CanSendMessages, bool HasStarted, PayoutAccount? PayoutAccount,
    IReadOnlyList<PendingChangeResponse> Changes, IReadOnlyList<MessageResponse> Messages);

public sealed record PendingChangeResponse(
    Guid Id, string Summary, string Status, ActorResponse RequestedBy, DateTimeOffset RequestedAt, DateTimeOffset EffectiveAt, DateTimeOffset? ClosedAt);

public sealed record MessageResponse(Guid Id, string Subject, string Body, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
