using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Security.GetSecurity;

[OwnerOnly]
public sealed record GetSecurityQuery : IQuery<SecurityResponse>;

/// <param name="CanSendMessages">False if the server has no mail settings. Then the owner only sees messages in the shop.</param>
/// <param name="AuditCopy">Empty if the audit log is only in the shop.</param>
/// <param name="HasStarted">After the first sale, sensitive changes wait 24 hours.</param>
public sealed record SecurityResponse(
    decimal? DailyRefundLimit, string? NotificationEmail, bool CanSendMessages, bool HasStarted, PayoutAccount? PayoutAccount,
    IReadOnlyList<PendingChangeResponse> Changes, IReadOnlyList<MessageResponse> Messages, AuditCopyResponse? AuditCopy);

/// <param name="Host">The server that gets a copy of the audit log.</param>
/// <param name="SentAt">Empty if nothing has arrived there yet.</param>
public sealed record AuditCopyResponse(string Host, DateTimeOffset? SentAt, DateTimeOffset? FailingSince);

public sealed record PendingChangeResponse(
    Guid Id, string Summary, string Status, ActorResponse RequestedBy, DateTimeOffset RequestedAt, DateTimeOffset EffectiveAt, DateTimeOffset? ClosedAt);

public sealed record MessageResponse(Guid Id, string Subject, string Body, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
