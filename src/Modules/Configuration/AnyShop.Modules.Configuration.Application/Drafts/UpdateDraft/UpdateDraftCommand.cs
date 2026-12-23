using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Configuration.Application.Drafts.UpdateDraft;

/// <summary>Replaces the title and all changes of an open draft.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record UpdateDraftCommand(Guid Id, int Revision, string? Title, List<ChangeInput>? Changes) : DraftCommand(Id, Revision);
