using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.Courier;

/// <summary>Who of the shop can bring an order of this location to a customer.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record GetCouriersQuery(Guid LocationId) : IQuery<IReadOnlyList<Colleague>>;

internal sealed class GetCouriersQueryHandler(IColleagues colleagues, ICurrentAccess access) : IQueryHandler<GetCouriersQuery, IReadOnlyList<Colleague>>
{
    public async Task<Result<IReadOnlyList<Colleague>>> HandleAsync(GetCouriersQuery query, CancellationToken ct) =>
        Result.From(access.Get().CanUse(query.LocationId) ? await colleagues.GetCouriersAsync(query.LocationId, ct) : []);
}
