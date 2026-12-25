using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reorder.SuggestReorder;

internal sealed class SuggestReorderCommandHandler(
    IReorderRepository suggestions, ICatalog catalog, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<SuggestReorderCommand, int>
{
    private const int MostAtOnce = 200;

    public async Task<Result<int>> HandleAsync(SuggestReorderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var inputs = checks.Items(command.Suggestions, "suggestions");
        checks.That(inputs.Count is > 0 and <= MostAtOnce, "suggestions", $"Send 1 to {MostAtOnce} suggestions at once.");
        checks.That(inputs.DistinctBy(s => (s.VariantId, s.LocationId)).Count() == inputs.Count, "suggestions", "A product appears twice for the same location.");
        var reasons = new List<string>();
        foreach (var (index, input) in inputs.Index())
        {
            Quantity.Check(checks, input.Quantity, $"suggestions.{index}.quantity");
            reasons.Add(checks.Text(input.Reason, $"suggestions.{index}.reason", "The reason", 300));
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var ids = inputs.Select(s => s.VariantId).ToList();
        var known = (await db.Query<StockLevel>().Where(l => ids.Contains(l.VariantId)
                && db.Query<Location>().Any(p => p.Id == l.LocationId && p.Id != Location.InTransitId && p.ClosedAt == null)).Select(l => new { l.VariantId, l.LocationId }).ToListAsync(ct))
            .Select(l => (l.VariantId, l.LocationId)).ToHashSet();
        if (inputs.Any(s => !known.Contains((s.VariantId, s.LocationId))))
        {
            return Error.InvalidField("suggestions", "A product was never in stock at its location, or the location is closed. Use only the IDs that you got.");
        }

        var variants = await catalog.GetVariantsAsync([.. ids.Distinct()], ct);
        if (!variants.IsSuccess || variants.Value.Values.Any(v => v.IsArchived))
        {
            return Error.InvalidField("suggestions", "A product is not bought in any more. Use only the IDs that you got.");
        }

        if (inputs.Select(s => variants.Value[s.VariantId].CheckQuantity(s.Quantity)).FirstOrDefault(p => p is not null) is { } divided)
        {
            return divided;
        }

        foreach (var old in (await suggestions.GetOpenAsync(ids, ct)).Where(o => inputs.Any(s => (s.VariantId, s.LocationId) == (o.VariantId, o.LocationId))))
        {
            old.Replace();
        }

        // First, because a product has one open suggestion for each location.
        await unitOfWork.SaveChangesAsync(ct);
        foreach (var (input, reason) in inputs.Zip(reasons))
        {
            suggestions.Add(ReorderSuggestion.Create(input.VariantId, input.LocationId, input.Quantity!.Value, reason, currentActor.Get(), clock.GetUtcNow()));
        }

        return inputs.Count;
    }
}
