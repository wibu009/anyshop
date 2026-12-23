using AnyShop.Modules.Catalog;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory;

/// <param name="Variant">As returned when the variant was locked.</param>
public sealed record StockLine(VariantInfo Variant, decimal Quantity, decimal UnitCost);

/// <summary>What other modules may use from inventory. Callers must have locked the variants first.</summary>
public interface IInventory
{
    /// <summary>Fails if the location does not exist.</summary>
    Task CheckLocationAsync(Guid locationId, CancellationToken ct);

    /// <summary>Takes sold goods out of stock, or fails if there is not enough (rule 3.4).</summary>
    Task IssueForSaleAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);

    /// <summary>Puts returned goods in resellable condition back into stock at their original cost (rule 4.4).</summary>
    Task TakeBackAsync(Guid returnId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);
}

internal sealed class InventoryService(
    AnyShopDbContext db, ICatalog catalog, ICurrentActor currentActor, TimeProvider clock) : IInventory
{
    public async Task CheckLocationAsync(Guid locationId, CancellationToken ct)
    {
        if (!await db.Set<Location>().AnyAsync(l => l.Id == locationId, ct))
        {
            throw new InvalidInputException(new Dictionary<string, string> { ["locationId"] = "Choose a location." });
        }
    }

    public async Task IssueForSaleAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        db.RequireTransaction();
        foreach (var line in lines)
        {
            var updated = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE stock_levels SET on_hand = on_hand - {line.Quantity}
                WHERE variant_id = {line.Variant.Id} AND location_id = {locationId} AND on_hand >= {line.Quantity}
                """, ct);
            if (updated == 0)
            {
                var onHand = await db.Set<StockLevel>()
                    .Where(l => l.VariantId == line.Variant.Id && l.LocationId == locationId)
                    .Select(l => l.OnHand).SingleOrDefaultAsync(ct);
                throw new RuleException("insufficient_stock",
                    $"Not enough stock of \"{line.Variant.ProductName}\" ({line.Variant.Sku}): "
                    + $"{DecimalStringConverter.Format(onHand)} available, {DecimalStringConverter.Format(line.Quantity)} requested.");
            }

            AddMovement(line, locationId, -line.Quantity, MovementReason.Sale, orderId);
        }

        await db.SaveChangesAsync(ct);
    }

    public Task TakeBackAsync(Guid returnId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct) =>
        AddStockAsync(returnId, MovementReason.Return, locationId, lines, ct);

    internal Task ReceiveAsync(Guid receiptId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct) =>
        AddStockAsync(receiptId, MovementReason.Receipt, locationId, lines, ct);

    private async Task AddStockAsync(
        Guid sourceId, MovementReason reason, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        db.RequireTransaction();
        foreach (var line in lines)
        {
            var onHand = await db.Set<StockLevel>().Where(l => l.VariantId == line.Variant.Id).SumAsync(l => l.OnHand, ct);
            await catalog.SetAverageCostAsync(line.Variant.Id,
                MovingAverage.After(onHand, line.Variant.AverageCost, line.Quantity, line.UnitCost), ct);
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO stock_levels (variant_id, location_id, on_hand)
                VALUES ({line.Variant.Id}, {locationId}, {line.Quantity})
                ON CONFLICT (variant_id, location_id) DO UPDATE SET on_hand = stock_levels.on_hand + excluded.on_hand
                """, ct);
            AddMovement(line, locationId, line.Quantity, reason, sourceId);
        }

        await db.SaveChangesAsync(ct);
    }

    private void AddMovement(StockLine line, Guid locationId, decimal quantity, MovementReason reason, Guid sourceId) =>
        db.Add(new StockMovement
        {
            VariantId = line.Variant.Id, LocationId = locationId, Quantity = quantity, UnitCost = line.UnitCost,
            Reason = reason, SourceId = sourceId, CreatedAt = clock.GetUtcNow(), Actor = currentActor.Get(),
        });
}
