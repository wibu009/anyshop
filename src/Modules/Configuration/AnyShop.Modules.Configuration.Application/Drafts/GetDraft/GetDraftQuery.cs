using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDraft;

public sealed record GetDraftQuery(Guid Id) : IQuery<DraftResponse>;
