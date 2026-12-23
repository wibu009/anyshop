using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDraft;

[Requires(Permission.PrepareConfiguration, Permission.PublishConfiguration)]
public sealed record GetDraftQuery(Guid Id) : IQuery<DraftResponse>;
