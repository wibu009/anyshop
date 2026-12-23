using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Configuration.Application.Drafts.DiscardDraft;

[Requires(Permission.PrepareConfiguration)]
public sealed record DiscardDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
