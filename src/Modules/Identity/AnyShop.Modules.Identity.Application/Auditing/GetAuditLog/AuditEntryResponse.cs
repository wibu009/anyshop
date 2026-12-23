using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;

/// <param name="HasValues">Whether the entry has values before and after. They can be large, so they are loaded one entry at a time.</param>
public sealed record AuditEntryResponse(
    long Id, DateTimeOffset CreatedAt, ActorResponse Actor, string Action, string SubjectType, string SubjectId, string Summary,
    bool HasValues);
