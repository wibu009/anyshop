using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;

public sealed record GetDraftsQuery : IQuery<IReadOnlyList<DraftSummaryResponse>>;

public sealed record DraftSummaryResponse(
    Guid Id, string Title, string Status, int Revision, bool IsApproved, ActorResponse CreatedBy, DateTimeOffset UpdatedAt);
