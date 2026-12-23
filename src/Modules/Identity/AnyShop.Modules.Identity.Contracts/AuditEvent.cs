using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Contracts;

/// <param name="Action">A stable name such as <c>draft.published</c>.</param>
/// <param name="Summary">One line for people.</param>
public sealed record AuditEvent(string Action, string SubjectType, string SubjectId, string Summary)
{
    public object? Before { get; init; }
    public object? After { get; init; }

    /// <summary>Only needed when nobody is signed in yet or the application acts by itself.</summary>
    public Actor? Actor { get; init; }
}
