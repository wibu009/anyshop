using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Configuration.Application.Drafts.ApproveDraft;

[Requires(Permission.PublishConfiguration)]
public sealed record ApproveDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
