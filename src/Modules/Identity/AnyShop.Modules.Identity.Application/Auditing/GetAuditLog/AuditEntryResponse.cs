using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;

public sealed record AuditEntryResponse(
    long Id, DateTimeOffset CreatedAt, ActorResponse Actor, string Action, string SubjectType, string SubjectId, string Summary,
    JsonNode? Before, JsonNode? After);
