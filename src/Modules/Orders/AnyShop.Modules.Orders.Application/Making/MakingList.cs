using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Making;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Making;

/// <summary>Finds what guests wait for: rounds of tables, sales at the counter, and orders of the web shop that can start.</summary>
internal sealed class MakingList(IReadDb db, ICatalog catalog, ICurrentAccess currentAccess, TimeProvider clock)
{
    /// <summary>Nobody makes a coffee from yesterday. This also keeps old sales away when a shop begins to use the list.</summary>
    private static readonly TimeSpan CounterTime = TimeSpan.FromHours(12);

    /// <param name="onlyId">One round or order, also if it is made already.</param>
    public async Task<IReadOnlyList<ToMake>> GetAsync(Guid? locationId, Guid? onlyId, CancellationToken ct)
    {
        // Asked first, because most shops sell far more goods from the shelf.
        var toOrder = await catalog.GetWithoutStockAsync(null, ct);
        if (toOrder.Count == 0)
        {
            return [];
        }

        var since = clock.GetUtcNow() - CounterTime;
        var made = db.Query<MadeTicket>();
        var rounds = await db.Query<TabRound>()
            .Where(r => r.CreatedAt >= since && (onlyId == null ? !made.Any(m => m.Id == r.Id) : r.Id == onlyId))
            .Join(db.Query<Tab>().Where(t => locationId == null || t.LocationId == locationId), r => r.TabId, t => t.Id, (r, t) => new { Round = r, t.Name, t.LocationId }).ToListAsync(ct);
        var roundIds = rounds.ConvertAll(r => r.Round.Id);
        var ordered = (await db.Query<TabLine>().Where(l => roundIds.Contains(l.RoundId) && l.Quantity > l.Cancelled && toOrder.Contains(l.VariantId)).ToListAsync(ct)).ToLookup(l => l.RoundId);

        var orders = (await db.Query<Order>().Include(o => o.Lines)
            .Where(o => (locationId == null || o.LocationId == locationId) && (onlyId == null ? !made.Any(m => m.Id == o.Id) : o.Id == onlyId)
                // What a table pays was made from its rounds.
                && o.TabId == null
                && ((o.Channel == OrderChannel.Counter && o.CreatedAt >= since)
                    // Some shops take weeks for an order, so this has no other limit.
                    || (o.Channel == OrderChannel.Online && o.Status == OrderStatus.Confirmed && o.FulfillmentStatus == FulfillmentStatus.Unfulfilled))
                && o.Lines.Any(l => toOrder.Contains(l.VariantId))
                // The guest of a till without a connection has the coffee already.
                && !db.Query<OfflineSale>().Any(s => s.Id == o.Id)).ToListAsync(ct))
            // Nobody makes what a customer has not paid yet, if they pay first.
            .Where(o => !o.IsWaitingForMoney).ToList();
        var lineIds = orders.SelectMany(o => o.Lines).Select(l => l.Id).ToList();
        var returned = (await db.Query<ReturnLine>().Where(l => lineIds.Contains(l.OrderLineId)).Select(l => new { l.OrderLineId, l.Quantity }).ToListAsync(ct))
            .ToLookup(l => l.OrderLineId, l => l.Quantity);

        // Customers of the web shop write phone numbers and door codes into a note (rule 2.14).
        var access = currentAccess.Get();
        var readsNotes = access.Has(Permission.ViewContacts) || access.Has(Permission.ManageOnlineOrders);
        var isToOrder = toOrder.ToHashSet();
        return
        [
            .. rounds.Select(r => new ToMake(r.Round.Id, r.LocationId, "Table", r.Name, r.Round.CreatedAt,
                    [.. ordered[r.Round.Id].OrderBy(l => l.Position).Select(l => new ToMakeLine(l.ProductName, l.Options, l.Note, l.Quantity - l.Cancelled))]))
                .Concat(orders.Select(o => new ToMake(o.Id, o.LocationId, o.Channel.ToString(), o.Number, o.CreatedAt,
                    [
                        .. o.Lines.Where(l => isToOrder.Contains(l.VariantId)).OrderBy(l => l.Position).Select(l => (Line: l, Left: l.Quantity - returned[l.Id].Sum())).Where(l => l.Left > 0)
                            .Select(l => o.Channel == OrderChannel.Counter || readsNotes ? new ToMakeLine(l.Line.ProductName, l.Line.Options, o.NoteOf(l.Line), l.Left)
                                : new ToMakeLine(l.Line.ProductName, l.Line.Options, null, l.Left, HasHiddenNote: o.NoteOf(l.Line) is not null)),
                    ])))
                .Where(t => t.Lines.Count > 0).OrderBy(t => t.OrderedAt),
        ];
    }
}

/// <param name="Kind">Table, Counter or Online.</param>
/// <param name="Name">The table, or the number of the order.</param>
public sealed record ToMake(Guid Id, Guid LocationId, string Kind, string Name, DateTimeOffset OrderedAt, IReadOnlyList<ToMakeLine> Lines);

/// <param name="HasHiddenNote">There is a note that this person may not read, so they have to ask somebody.</param>
public sealed record ToMakeLine(string ProductName, string Options, string? Note, decimal Quantity, bool HasHiddenNote = false);
