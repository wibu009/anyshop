using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Configuration.Application.Drafts.PublishDraft;

[Requires(Permission.PublishConfiguration)]
public sealed record PublishDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
