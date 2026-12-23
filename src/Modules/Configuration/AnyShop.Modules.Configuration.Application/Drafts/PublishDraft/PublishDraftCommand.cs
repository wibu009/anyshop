namespace AnyShop.Modules.Configuration.Application.Drafts.PublishDraft;

public sealed record PublishDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
