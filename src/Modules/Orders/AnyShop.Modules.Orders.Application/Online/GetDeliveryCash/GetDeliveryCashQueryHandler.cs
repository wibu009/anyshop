using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;

internal sealed class GetDeliveryCashQueryHandler(OwedCash owed) : IQueryHandler<GetDeliveryCashQuery, IReadOnlyList<OwedDeliveryCash>>
{
    public async Task<Result<IReadOnlyList<OwedDeliveryCash>>> HandleAsync(GetDeliveryCashQuery query, CancellationToken ct) =>
        Result.From(await owed.GetAsync(ct));
}
