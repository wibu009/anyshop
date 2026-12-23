using AnyShop.Modules.Catalog;
using AnyShop.Modules.Identity;
using AnyShop.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Inventory;

public sealed record LocationResponse(Guid Id, string Name);
public sealed record StockLevelResponse(Guid VariantId, Guid LocationId, decimal OnHand);
public sealed record MovementResponse(
    long Id, Guid VariantId, Guid LocationId, decimal Quantity, decimal UnitCost, string Reason, Guid SourceId,
    DateTimeOffset CreatedAt, ActorResponse Actor);
public sealed record ReceiptLineRequest(Guid VariantId, decimal? Quantity, decimal? UnitCost);
public sealed record ReceiveGoodsRequest(Guid Id, Guid LocationId, List<ReceiptLineRequest>? Lines);
public sealed record ReceiptLineResponse(Guid VariantId, decimal Quantity, decimal UnitCost);
public sealed record ReceiptResponse(
    Guid Id, Guid LocationId, DateTimeOffset CreatedAt, ActorResponse Actor, IReadOnlyList<ReceiptLineResponse> Lines);

public static class InventoryModule
{
    private const int MaxLines = 200;
    private const int PageSize = 100;

    public static IServiceCollection AddInventory(this IServiceCollection services) =>
        services.AddScoped<InventoryService>().AddScoped<IInventory>(s => s.GetRequiredService<InventoryService>());

    public static void MapInventory(this IEndpointRouteBuilder api)
    {
        api.MapGet("/locations", async (AnyShopDbContext db, CancellationToken ct) =>
            await db.Set<Location>().OrderBy(l => l.Name).Select(l => new LocationResponse(l.Id, l.Name)).ToListAsync(ct));
        api.MapGet("/stock-levels", async (AnyShopDbContext db, CancellationToken ct) =>
            await db.Set<StockLevel>().Select(l => new StockLevelResponse(l.VariantId, l.LocationId, l.OnHand)).ToListAsync(ct));
        api.MapGet("/stock-movements", ListMovementsAsync);
        api.MapPost("/goods-receipts", ReceiveAsync);
    }

    /// <summary>Creates a location that the application itself needs, unless it exists.</summary>
    public static async Task EnsureLocationAsync(AnyShopDbContext db, string name, CancellationToken ct)
    {
        if (!await db.Set<Location>().AnyAsync(l => l.Name == name, ct))
        {
            db.Add(new Location { Id = Guid.CreateVersion7(), Name = name });
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task<IResult> ListMovementsAsync(
        AnyShopDbContext db, IActorNames actorNames, Guid? variantId, long? before, CancellationToken ct)
    {
        var movements = await db.Set<StockMovement>()
            .Where(m => (variantId == null || m.VariantId == variantId) && (before == null || m.Id < before))
            .OrderByDescending(m => m.Id).Take(PageSize).AsNoTracking().ToListAsync(ct);
        var name = await actorNames.LoadAsync(movements.Select(m => m.Actor), ct);
        return Results.Ok(movements.Select(m => new MovementResponse(
            m.Id, m.VariantId, m.LocationId, m.Quantity, m.UnitCost, m.Reason.ToString(), m.SourceId, m.CreatedAt, name(m.Actor))));
    }

    private static async Task<IResult> ReceiveAsync(
        ReceiveGoodsRequest request, AnyShopDbContext db, InventoryService inventory, ICatalog catalog,
        Currency currency, ICurrentActor currentActor, IActorNames actorNames, TimeProvider clock, CancellationToken ct)
    {
        var lines = InputChecks.Items(request.Lines, "lines");
        var checks = new InputChecks();
        RequestIds.Check(checks, request.Id);
        checks.That(lines.Count is > 0 and <= MaxLines, "lines", $"A receipt needs 1 to {MaxLines} lines.");
        checks.That(lines.DistinctBy(l => l.VariantId).Count() == lines.Count, "lines", "A product appears twice.");
        foreach (var (index, line) in lines.Index())
        {
            Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            currency.CheckUnitAmount(checks, line.UnitCost, $"lines.{index}.unitCost", "Unit cost");
        }

        checks.ThrowIfAny();
        var fingerprint = RequestIds.Fingerprint(new { request.LocationId, Lines = lines.OrderBy(l => l.VariantId) });

        var (receipt, created) = await db.InTransactionAsync($"goods-receipt:{request.Id}", async () =>
        {
            var existing = await db.Set<GoodsReceipt>().Include(r => r.Lines).SingleOrDefaultAsync(r => r.Id == request.Id, ct);
            if (existing is not null)
            {
                RequestIds.CheckSameContent(existing.Fingerprint, fingerprint);
                return (existing, false);
            }

            await inventory.CheckLocationAsync(request.LocationId, ct);
            var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct);

            var receipt = new GoodsReceipt
            {
                Id = request.Id, LocationId = request.LocationId, CreatedAt = clock.GetUtcNow(),
                Actor = currentActor.Get(), Fingerprint = fingerprint,
            };
            receipt.Lines.AddRange(lines.Select(l => new GoodsReceiptLine
            {
                Id = Guid.CreateVersion7(), VariantId = l.VariantId, Quantity = l.Quantity!.Value, UnitCost = l.UnitCost!.Value,
            }));
            db.Add(receipt);
            await inventory.ReceiveAsync(receipt.Id, receipt.LocationId,
                [.. receipt.Lines.Select(l => new StockLine(variants[l.VariantId], l.Quantity, l.UnitCost))], ct);
            return (receipt, true);
        }, ct);

        var name = await actorNames.LoadAsync([receipt.Actor], ct);
        var response = new ReceiptResponse(receipt.Id, receipt.LocationId, receipt.CreatedAt, name(receipt.Actor),
            [.. receipt.Lines.Select(l => new ReceiptLineResponse(l.VariantId, l.Quantity, l.UnitCost))]);
        return created ? Results.Created((string?)null, response) : Results.Ok(response);
    }
}
