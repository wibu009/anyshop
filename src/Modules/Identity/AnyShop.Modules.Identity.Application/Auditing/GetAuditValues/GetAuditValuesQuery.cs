using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditValues;

public sealed record GetAuditValuesQuery(long Id) : IQuery<AuditValuesResponse>;

public sealed record AuditValuesResponse(JsonNode? Before, JsonNode? After);
