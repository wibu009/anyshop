using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Offline.GetTills;

[OwnerOnly]
public sealed record GetTillsQuery : IQuery<IReadOnlyList<TillResponse>>;

/// <param name="Prefix">The order numbers of the till start with it.</param>
/// <param name="LastSaleAt">When the last sale of the till arrived.</param>
public sealed record TillResponse(
    Guid Id, string Prefix, string Name, Guid LocationId, string Status, DateTimeOffset RequestedAt, ActorResponse RequestedBy, DateTimeOffset? LastSaleAt);
