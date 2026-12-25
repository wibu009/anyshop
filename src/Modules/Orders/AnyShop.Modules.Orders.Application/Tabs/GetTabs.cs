using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Tabs;

/// <summary>The open tabs of a location.</summary>
[Requires(Permission.Sell)]
public sealed record GetTabsQuery(Guid LocationId) : IQuery<IReadOnlyList<TabResponse>>;

/// <param name="Lines">Also what is paid already. What was taken off is missing.</param>
public sealed record TabResponse(Guid Id, string Name, DateTimeOffset OpenedAt, IReadOnlyList<TabLineResponse> Lines);

/// <param name="Open">What somebody still has to pay for.</param>
public sealed record TabLineResponse(
    Guid Id, Guid VariantId, string ProductName, string Options, string? Note, decimal UnitPrice, decimal Quantity, decimal Open, DateTimeOffset OrderedAt, UnitOfMeasure Unit);

internal sealed class GetTabsQueryHandler(IReadDb db, IInventory inventory) : IQueryHandler<GetTabsQuery, IReadOnlyList<TabResponse>>
{
    public async Task<Result<IReadOnlyList<TabResponse>>> HandleAsync(GetTabsQuery query, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(query.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var tabs = await db.Query<Tab>().Where(t => t.LocationId == query.LocationId && t.ClosedAt == null).OrderBy(t => t.OpenedAt)
            .Include(t => t.Lines).ToListAsync(ct);
        var rounds = await db.Query<TabRound>().Where(r => tabs.Select(t => t.Id).Contains(r.TabId)).ToDictionaryAsync(r => r.Id, r => r.CreatedAt, ct);
        return Result.From<IReadOnlyList<TabResponse>>(tabs.ConvertAll(tab => new TabResponse(tab.Id, tab.Name, tab.OpenedAt,
        [
            .. tab.Lines.Where(l => l.Quantity > l.Cancelled).OrderBy(l => l.Position)
                .Select(l => new TabLineResponse(l.Id, l.VariantId, l.ProductName, l.Options, l.Note, l.UnitPrice, l.Quantity - l.Cancelled, l.Open, rounds[l.RoundId], l.Unit)),
        ])));
    }
}
