using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Domain.Auditing;

/// <summary>One entry of the audit log. Rows are only ever added.</summary>
public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    public long Id { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Action { get; private set; } = null!;
    public string SubjectType { get; private set; } = null!;
    public string SubjectId { get; private set; } = null!;
    public string Summary { get; private set; } = null!;
    public string? Before { get; private set; }
    public string? After { get; private set; }

    public static AuditEntry Create(
        string action, string subjectType, string subjectId, string summary, string? before, string? after, Actor actor,
        DateTimeOffset now) =>
        new()
        {
            Action = action, SubjectType = subjectType, SubjectId = subjectId, Summary = summary, Before = before, After = after,
            Actor = actor, CreatedAt = now,
        };
}
