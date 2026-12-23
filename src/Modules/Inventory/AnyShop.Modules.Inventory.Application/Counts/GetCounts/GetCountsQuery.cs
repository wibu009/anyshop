using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Counts.GetCounts;

[Requires(Permission.AdjustStock)]
public sealed record GetCountsQuery : IQuery<IReadOnlyList<CountSummaryResponse>>;

public sealed record CountSummaryResponse(
    Guid Id, Guid LocationId, string Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, ActorResponse Actor, int Lines);
