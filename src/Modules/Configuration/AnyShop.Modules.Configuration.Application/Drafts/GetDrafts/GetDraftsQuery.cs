using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;

/// <param name="IsOpen">Drafts that wait for a decision, or the ones that are published or discarded.</param>
/// <param name="Before">The last draft of the previous page; the next page continues after it.</param>
[Requires(Permission.PrepareConfiguration, Permission.PublishConfiguration)]
public sealed record GetDraftsQuery(bool IsOpen, Guid? Before) : IQuery<IReadOnlyList<DraftSummaryResponse>>;

public sealed record DraftSummaryResponse(
    Guid Id, string Title, string Status, int Revision, bool IsApproved, ActorResponse CreatedBy, ActorResponse UpdatedBy,
    DateTimeOffset UpdatedAt);
