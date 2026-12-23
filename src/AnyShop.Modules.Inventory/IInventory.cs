using AnyShop.Modules.Catalog;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory;

public sealed record StockLine(VariantInfo Variant, decimal Quantity);

/// <summary>What other modules may use from inventory. Callers must have locked the variants first.</summary>
public interface IInventory
{
    Task<string> GetLocationNameAsync(Guid locationId, CancellationToken ct);

    /// <summary>Takes sold goods out of stock, or fails without changes if there is not enough (rule 3.4).</summary>
    Task IssueForSaleAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);
}

internal sealed class InventoryService(AnyShopDbContext db, TimeProvider clock) : IInventory
{
    public async Task<string> GetLocationNameAsync(Guid locationId, CancellationToken ct) =>
        await db.Set<Location>().Where(l => l.Id == locationId).Select(l => l.Name).SingleOrDefaultAsync(ct)
            ?? throw new InvalidInputException(new Dictionary<string, string> { ["locationId"] = "Choose a location." });

    public async Task IssueForSaleAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        db.RequireTransaction();
        foreach (var (variant, quantity) in lines)
        {
            var updated = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE stock_levels SET on_hand = on_hand - {quantity}
                WHERE variant_id = {variant.Id} AND location_id = {locationId} AND on_hand >= {quantity}
                """, ct);
            if (updated == 0)
            {
                var onHand = await db.Set<StockLevel>()
                    .Where(l => l.VariantId == variant.Id && l.LocationId == locationId)
                    .Select(l => l.OnHand).SingleOrDefaultAsync(ct);
                throw new RuleException("insufficient_stock",
                    $"Not enough stock of \"{variant.ProductName}\" ({variant.Sku}): {DecimalStringConverter.Format(onHand)} available, "
                    + $"{DecimalStringConverter.Format(quantity)} requested.");
            }

            AddMovement(variant.Id, locationId, -quantity, MovementReason.Sale, orderId);
        }

        await db.SaveChangesAsync(ct);
    }

    internal async Task ReceiveAsync(GoodsReceipt receipt, CancellationToken ct)
    {
        db.RequireTransaction();
        foreach (var line in receipt.Lines)
        {
            await AddStockAsync(line.VariantId, receipt.LocationId, line.Quantity, ct);
            AddMovement(line.VariantId, receipt.LocationId, line.Quantity, MovementReason.Receipt, receipt.Id);
        }

        await db.SaveChangesAsync(ct);
    }

    private Task AddStockAsync(Guid variantId, Guid locationId, decimal quantity, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO stock_levels (variant_id, location_id, on_hand) VALUES ({variantId}, {locationId}, {quantity})
            ON CONFLICT (variant_id, location_id) DO UPDATE SET on_hand = stock_levels.on_hand + excluded.on_hand
            """, ct);

    private void AddMovement(Guid variantId, Guid locationId, decimal quantity, MovementReason reason, Guid sourceId) =>
        db.Add(new StockMovement
        {
            VariantId = variantId, LocationId = locationId, Quantity = quantity,
            Reason = reason, SourceId = sourceId, CreatedAt = clock.GetUtcNow(),
        });
}
