namespace AnyShop.Modules.Configuration.Application.Drafts.UpdateDraft;

/// <summary>Replaces the title and all changes of an open draft.</summary>
public sealed record UpdateDraftCommand(Guid Id, int Revision, string? Title, List<ChangeInput>? Changes) : DraftCommand(Id, Revision);
