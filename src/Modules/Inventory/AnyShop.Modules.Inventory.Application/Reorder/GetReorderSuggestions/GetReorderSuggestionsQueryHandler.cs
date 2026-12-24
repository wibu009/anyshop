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
    : IQueryHandler<GetReorderSuggestionsQuery, ReorderSuggestionsResponse>
{
    /// <summary>Of the open ones, and of the others.</summary>
    private const int Most = 500;

    public async Task<Result<ReorderSuggestionsResponse>> HandleAsync(GetReorderSuggestionsQuery query, CancellationToken ct)
    {
        var (locationIds, recently) = (access.Get().LocationIds, clock.GetUtcNow().AddDays(-28));
        var mine = db.Query<ReorderSuggestion>().Where(s => locationIds == null || locationIds.Contains(s.LocationId));
        var open = mine.Where(s => s.Status == SuggestionStatus.Open);
        var openCount = await open.CountAsync(ct);
        var ids = await open.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id).Take(Most).Select(s => s.Id).ToListAsync(ct);
        // Accepted goods stay until somebody ordered them.
        ids.AddRange(await mine.Where(s => s.Status == SuggestionStatus.Accepted
                || ((s.Status == SuggestionStatus.Ordered || s.Status == SuggestionStatus.Dismissed) && s.DecidedAt > recently))
            .OrderBy(s => s.Status != SuggestionStatus.Accepted).ThenByDescending(s => s.DecidedAt).Take(Most).Select(s => s.Id).ToListAsync(ct));
        var rows = await db.Query<ReorderSuggestion>().Where(s => ids.Contains(s.Id))
            .Join(db.Query<Location>(), s => s.LocationId, l => l.Id, (s, l) => new
            {
                Suggestion = s, Location = l.Name,
                Level = db.Query<StockLevel>().FirstOrDefault(x => x.VariantId == s.VariantId && x.LocationId == s.LocationId),
            })
            .OrderBy(x => x.Location).ThenByDescending(x => x.Suggestion.CreatedAt).ThenBy(x => x.Suggestion.Id).ToListAsync(ct);
        var variants = await catalog.GetVariantsAsync([.. rows.Select(x => x.Suggestion.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var names = await actorNames.LoadAsync([.. rows.Select(x => x.Suggestion.Actor), .. rows.Select(x => x.Suggestion.DecidedBy).OfType<Actor>()], ct);
        // An archived product is not bought in any more, whatever was suggested before.
        return new ReorderSuggestionsResponse(rows.FindAll(x => x.Suggestion.Status != SuggestionStatus.Open || !variants.Value[x.Suggestion.VariantId].IsArchived).ConvertAll(x =>
        {
            var (s, variant) = (x.Suggestion, variants.Value[x.Suggestion.VariantId]);
            return new ReorderSuggestionResponse(s.Id, s.VariantId, s.LocationId, variant.Label, variant.Sku, x.Location, x.Level?.OnHand ?? 0,
                x.Level?.Reserved ?? 0, s.Quantity, s.Reason, s.Status.ToString(), s.CreatedAt, names[s.Actor], s.DecidedAt,
                s.DecidedBy is null ? null : names[s.DecidedBy], s.OrderedAt);
        }), Math.Max(0, openCount - Most));
    }
}
