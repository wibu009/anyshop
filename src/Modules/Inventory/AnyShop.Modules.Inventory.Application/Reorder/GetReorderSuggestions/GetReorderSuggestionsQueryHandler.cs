using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Reorder.GetReorderSuggestions;

internal sealed class GetReorderSuggestionsQueryHandler(
    IReadDb db, ICatalog catalog, IActorNames actorNames, ICurrentAccess access, TimeProvider clock)
    : IQueryHandler<GetReorderSuggestionsQuery, IReadOnlyList<ReorderSuggestionResponse>>
{
    private const int Most = 1000;

    public async Task<Result<IReadOnlyList<ReorderSuggestionResponse>>> HandleAsync(GetReorderSuggestionsQuery query, CancellationToken ct)
    {
        var (locationIds, recently) = (access.Get().LocationIds, clock.GetUtcNow().AddDays(-28));
        var rows = await db.Query<ReorderSuggestion>()
            .Where(s => locationIds == null || locationIds.Contains(s.LocationId))
            .Where(s => s.Status == SuggestionStatus.Open || (s.Status != SuggestionStatus.Replaced && s.DecidedAt > recently))
            .Join(db.Query<Location>(), s => s.LocationId, l => l.Id, (s, l) => new
            {
                Suggestion = s, Location = l.Name,
                Level = db.Query<StockLevel>().FirstOrDefault(x => x.VariantId == s.VariantId && x.LocationId == s.LocationId),
            })
            .OrderBy(x => x.Suggestion.Status != SuggestionStatus.Open).ThenByDescending(x => x.Suggestion.CreatedAt).ThenBy(x => x.Suggestion.Id)
            .Take(Most).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. rows.Select(x => x.Suggestion.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var names = await actorNames.LoadAsync([.. rows.Select(x => x.Suggestion.Actor), .. rows.Select(x => x.Suggestion.DecidedBy).OfType<Actor>()], ct);
        return rows.ConvertAll(x =>
        {
            var (s, variant) = (x.Suggestion, variants.Value[x.Suggestion.VariantId]);
            return new ReorderSuggestionResponse(s.Id, s.VariantId, s.LocationId, variant.Label, variant.Sku, x.Location, x.Level?.OnHand ?? 0,
                x.Level?.Reserved ?? 0, s.Quantity, s.Reason, s.Status.ToString(), s.CreatedAt, names[s.Actor], s.DecidedAt,
                s.DecidedBy is null ? null : names[s.DecidedBy]);
        });
    }
}
