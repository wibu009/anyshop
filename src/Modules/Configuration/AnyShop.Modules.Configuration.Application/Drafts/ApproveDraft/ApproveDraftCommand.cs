namespace AnyShop.Modules.Configuration.Application.Drafts.ApproveDraft;

public sealed record ApproveDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
