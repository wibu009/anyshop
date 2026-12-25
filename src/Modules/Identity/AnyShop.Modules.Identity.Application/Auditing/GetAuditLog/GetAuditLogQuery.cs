using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;

/// <param name="Before">The last entry of the previous page; the next page continues after it.</param>
/// <param name="Account">Only what this account did.</param>
[Requires(Permission.ViewAuditLog)]
public sealed record GetAuditLogQuery(long? Before, Guid? Account = null) : IQuery<IReadOnlyList<AuditEntryResponse>>;
