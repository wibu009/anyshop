using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;

/// <param name="Before">The last entry of the previous page; the next page continues after it.</param>
[Requires(Permission.ViewAuditLog)]
public sealed record GetAuditLogQuery(long? Before) : IQuery<IReadOnlyList<AuditEntryResponse>>;
