using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application;

internal sealed class InventoryService(
    IStockRepository stock, ILocationRepository locations, ICatalog catalog, IUnitOfWork unitOfWork,
    ICurrentActor currentActor, TimeProvider clock) : IInventory
{
    public async Task<Result> CheckLocationAsync(Guid locationId, CancellationToken ct) =>
        await locations.ExistsAsync(locationId, ct) ? Result.Success : LocationErrors.NotChosen;

    public async Task<Result> IssueForSaleAsync(
        Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var levels = await GetLevelsAsync(lines, ct);
        foreach (var (variant, quantity, unitCost) in lines)
        {
            var level = levels.SingleOrDefault(l => l.VariantId == variant.Id && l.LocationId == locationId);
            if (level?.TryRemove(quantity) != true)
            {
                return StockErrors.Insufficient(variant.ProductName, variant.Sku, level?.OnHand ?? 0, quantity);
            }

            Record(variant.Id, locationId, -quantity, unitCost, MovementReason.Sale, orderId);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }

    public Task TakeBackAsync(Guid returnId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct) =>
        BringInAsync(returnId, MovementReason.Return, locationId, lines, ct);

    public Task ReceiveAsync(Guid receiptId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct) =>
        BringInAsync(receiptId, MovementReason.Receipt, locationId, lines, ct);

    private async Task BringInAsync(
        Guid sourceId, MovementReason reason, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct)
    {
        var levels = await GetLevelsAsync(lines, ct);
        foreach (var (variant, quantity, unitCost) in lines)
        {
            var shopLevels = levels.Where(l => l.VariantId == variant.Id).ToList();
            var average = MovingAverage.After(shopLevels.Sum(l => l.OnHand), variant.AverageCost, quantity, unitCost);
            await catalog.SetAverageCostAsync(variant.Id, average, ct);

            var level = shopLevels.SingleOrDefault(l => l.LocationId == locationId);
            if (level is null)
            {
                level = StockLevel.Empty(variant.Id, locationId);
                stock.Add(level);
            }

            level.Add(quantity);
            Record(variant.Id, locationId, quantity, unitCost, reason, sourceId);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<StockLine> lines, CancellationToken ct) =>
        stock.GetLevelsAsync([.. lines.Select(l => l.Variant.Id)], ct);

    private void Record(Guid variantId, Guid locationId, decimal quantity, decimal unitCost, MovementReason reason, Guid sourceId) =>
        stock.Add(StockMovement.Create(
            variantId, locationId, quantity, unitCost, reason, sourceId, currentActor.Get(), clock.GetUtcNow()));
}
