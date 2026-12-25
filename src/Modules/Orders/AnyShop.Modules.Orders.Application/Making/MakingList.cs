using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Making;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Making;

/// <summary>Finds what guests wait for: rounds of tables, sales at the counter, and orders of the web shop that can start.</summary>
internal sealed class MakingList(IReadDb db, ICatalog catalog, TimeProvider clock)
{
    /// <summary>Nobody makes a coffee from yesterday. This also keeps old sales away when a shop begins to use the list.</summary>
    private static readonly TimeSpan CounterTime = TimeSpan.FromHours(12);

    /// <summary>Somebody can order in the web shop for the next days.</summary>
    private static readonly TimeSpan OnlineTime = TimeSpan.FromDays(14);

    /// <param name="onlyId">One round or order, also if it is made already.</param>
    public async Task<IReadOnlyList<ToMake>> GetAsync(Guid? locationId, Guid? onlyId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (since, onlineSince) = (now - CounterTime, now - OnlineTime);
        var made = db.Query<MadeTicket>();
        var rounds = await db.Query<TabRound>()
            .Where(r => r.CreatedAt >= since && (onlyId == null ? !made.Any(m => m.Id == r.Id) : r.Id == onlyId))
            .Join(db.Query<Tab>().Where(t => locationId == null || t.LocationId == locationId), r => r.TabId, t => t.Id, (r, t) => new { Round = r, t.Name, t.LocationId }).ToListAsync(ct);
        var roundIds = rounds.ConvertAll(r => r.Round.Id);
        var ordered = (await db.Query<TabLine>().Where(l => roundIds.Contains(l.RoundId) && l.Quantity > l.Cancelled).ToListAsync(ct)).ToLookup(l => l.RoundId);

        var orders = (await db.Query<Order>().Include(o => o.Lines)
            .Where(o => (locationId == null || o.LocationId == locationId) && (onlyId == null ? !made.Any(m => m.Id == o.Id) : o.Id == onlyId)
                // What a table pays was made from its rounds.
                && o.TabId == null && o.PaymentStatus != PaymentStatus.Refunded
                && ((o.Channel == OrderChannel.Counter && o.CreatedAt >= since)
                    || (o.Channel == OrderChannel.Online && o.CreatedAt >= onlineSince && o.Status == OrderStatus.Confirmed && o.FulfillmentStatus == FulfillmentStatus.Unfulfilled))
                // The guest of a till without a connection has the coffee already.
                && !db.Query<OfflineSale>().Any(s => s.Id == o.Id)).ToListAsync(ct))
            // Nobody makes what a customer has not paid yet, if they pay first.
            .Where(o => !o.IsWaitingForMoney).ToList();

        var isMade = (await catalog.GetWithoutStockAsync(
            [.. ordered.SelectMany(g => g).Select(l => l.VariantId).Concat(orders.SelectMany(o => o.Lines).Select(l => l.VariantId)).Distinct()], ct)).ToHashSet();
        return
        [
            .. rounds.Select(r => new ToMake(r.Round.Id, r.LocationId, "Table", r.Name, r.Round.CreatedAt,
                    [.. ordered[r.Round.Id].Where(l => isMade.Contains(l.VariantId)).OrderBy(l => l.Position).Select(l => new ToMakeLine(l.ProductName, l.Options, l.Note, l.Quantity - l.Cancelled))]))
                .Concat(orders.Select(o => new ToMake(o.Id, o.LocationId, o.Channel.ToString(), o.Number, o.CreatedAt,
                    [.. o.Lines.Where(l => isMade.Contains(l.VariantId)).OrderBy(l => l.Position).Select(l => new ToMakeLine(l.ProductName, l.Options, o.NoteOf(l), l.Quantity))])))
                .Where(t => t.Lines.Count > 0).OrderBy(t => t.OrderedAt),
        ];
    }
}

/// <param name="Kind">Table, Counter or Online.</param>
/// <param name="Name">The table, or the number of the order.</param>
public sealed record ToMake(Guid Id, Guid LocationId, string Kind, string Name, DateTimeOffset OrderedAt, IReadOnlyList<ToMakeLine> Lines);

public sealed record ToMakeLine(string ProductName, string Options, string? Note, decimal Quantity);
