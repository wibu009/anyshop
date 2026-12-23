using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts;

internal static class DraftAudit
{
    public static AuditEvent For(Draft draft, string action, string verb) =>
        new($"draft.{action}", "Draft", draft.Id.ToString(), $"{verb} the draft \"{draft.Title}\", revision {draft.Revision}");

    public static object Content(Draft draft) => new { draft.Revision, draft.Title, draft.BaseVersion, draft.Changes };
}
