using System.Text.Json.Nodes;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Application.Front.PreviewFront;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Front;

/// <summary>The web shop as it would be after publishing a draft.</summary>
internal sealed class DraftFront(IWebShop shop, IConfigurationReader configuration, FrontReader reader)
{
    /// <param name="findEvent">Which event of the draft to show.</param>
    public async Task<Result<FrontPreviewResponse>> ReadAsync(Guid draftId, Func<IReadOnlyDictionary<string, JsonObject>, JsonObject?> findEvent, CancellationToken ct)
    {
        var themes = await configuration.GetDraftItemsAsync(draftId, ThemeSection.SectionName, ct);
        var pages = await configuration.GetDraftItemsAsync(draftId, PagesSection.SectionName, ct);
        var events = await configuration.GetDraftItemsAsync(draftId, EventsSection.SectionName, ct);
        if (themes is null || pages is null || events is null)
        {
            return Error.NotFound("This draft does not exist or is closed.");
        }

        var shownEvent = findEvent(events);
        var seen = new Dictionary<string, JsonObject>(pages);
        if (shownEvent?[EventDefinition.HomeField] is JsonObject eventHome)
        {
            seen[PageDefinition.HomeKey] = eventHome;
        }

        var shown = new List<FrontPageResponse>();
        foreach (var (key, page) in seen.Where(p => !PageDefinition.Check(p.Key, p.Value).Any()))
        {
            shown.Add(await reader.ReadPageAsync(key, page, ct));
        }

        return new FrontPreviewResponse(await reader.ReadAsync(themes, pages, events, shownEvent, await shop.IsOpenAsync(ct), ct), shown);
    }
}
