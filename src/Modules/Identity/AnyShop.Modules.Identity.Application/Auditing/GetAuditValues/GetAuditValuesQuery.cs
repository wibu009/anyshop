using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditValues;

[Requires(Permission.ViewAuditLog)]
public sealed record GetAuditValuesQuery(long Id) : IQuery<AuditValuesResponse>;

public sealed record AuditValuesResponse(JsonNode? Before, JsonNode? After);
