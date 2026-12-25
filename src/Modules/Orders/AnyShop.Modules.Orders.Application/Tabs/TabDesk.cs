using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Tabs;

/// <summary>The steps that everything about tabs has in common.</summary>
internal sealed class TabDesk(ITabRepository tabs, IReadDb db, IUnitOfWork unitOfWork, ICurrentAccess access, TimeProvider clock)
{
    /// <summary>Locks a tab at a location of the signed-in person.</summary>
    public async Task<Result<Tab>> LockAsync(Guid id, CancellationToken ct) =>
        await tabs.LockAsync(id, ct) is { } tab && access.Get().CanUse(tab.LocationId) ? tab.ClosedAt is null ? tab : TabErrors.Closed(tab.Name) : TabErrors.NotFound;

    /// <summary>The open tab of a table, locked. Opens one if the table has none.</summary>
    public async Task<Result<Tab>> OpenByNameAsync(Guid locationId, string name, CancellationToken ct)
    {
        var key = Tab.KeyOf(name);
        var known = db.Query<Tab>().Where(t => t.LocationId == locationId && t.ClosedAt == null && t.NameKey == key).Select(t => (Guid?)t.Id);
        if (await known.SingleOrDefaultAsync(ct) is { } id)
        {
            // Its guests may pay or move in exactly this moment.
            return await tabs.LockAsync(id, ct) is { ClosedAt: null } tab && tab.NameKey == key ? tab : TabErrors.Changed(name);
        }

        await unitOfWork.LockAsync($"tab-names:{locationId}", ct);
        if (await tabs.IsNameTakenAsync(locationId, name, Guid.Empty, ct))
        {
            return TabErrors.Changed(name);
        }

        var opened = Tab.Open(Guid.CreateVersion7(), locationId, name, clock.GetUtcNow());
        tabs.Add(opened);
        return opened;
    }

    /// <summary>
    /// Looks up the lines that the guests ordered before. The sale takes their names and prices from the tab, never from the
    /// request.
    /// </summary>
    /// <param name="isForReal">Then the tab is locked, so nobody else can pay the same lines.</param>
    /// <returns>No tab if the sale has none.</returns>
    public async Task<Result<(Tab? Tab, SaleContent Sale)>> FillInAsync(Guid? tabId, Guid locationId, SaleContent sale, bool isForReal, CancellationToken ct)
    {
        if (tabId is not { } id)
        {
            // A line of a tab without its tab stops when the sale is priced.
            return (null, sale);
        }

        Tab? tab;
        if (isForReal)
        {
            var locked = await LockAsync(id, ct);
            if (!locked.IsSuccess)
            {
                return locked.Error;
            }

            tab = locked.Value;
        }
        else
        {
            tab = await db.Query<Tab>().Include(t => t.Lines).SingleOrDefaultAsync(t => t.Id == id, ct);
        }

        if (tab is null || tab.LocationId != locationId)
        {
            return TabErrors.NotFound;
        }

        var ordered = tab.Lines.ToDictionary(l => l.Id);
        var lines = new List<SaleLine>();
        foreach (var line in sale.Lines)
        {
            if (line.TabLineId is not { } lineId)
            {
                lines.Add(line);
                continue;
            }

            if (!ordered.TryGetValue(lineId, out var known) || known.VariantId != line.VariantId || line.Quantity > known.Open)
            {
                return TabErrors.Changed(tab.Name);
            }

            lines.Add(line with { Ordered = known });
        }

        return (tab, sale with { Lines = lines });
    }
}
