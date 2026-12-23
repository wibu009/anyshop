namespace AnyShop.Modules.Configuration.Application.Drafts.DiscardDraft;

public sealed record DiscardDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
