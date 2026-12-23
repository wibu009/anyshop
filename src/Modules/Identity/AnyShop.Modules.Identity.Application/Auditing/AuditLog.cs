using System.Text.Json;
using System.Text.Json.Serialization;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Serialization;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Auditing;

namespace AnyShop.Modules.Identity.Application.Auditing;

internal sealed class AuditLog(IAuditRepository entries, ICurrentActor currentActor, TimeProvider clock) : IAuditLog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new DecimalStringConverter(), new JsonStringEnumConverter() },
    };

    public void Record(AuditEvent auditEvent) =>
        entries.Add(AuditEntry.Create(
            auditEvent.Action, auditEvent.SubjectType, auditEvent.SubjectId, auditEvent.Summary,
            ToJson(auditEvent.Before), ToJson(auditEvent.After), auditEvent.Actor ?? currentActor.Get(), clock.GetUtcNow()));

    private static string? ToJson(object? value) => value is null ? null : JsonSerializer.Serialize(value, Json);
}
