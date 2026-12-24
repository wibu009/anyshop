using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Front.PreviewFront;

internal sealed class PreviewFrontQueryHandler(IWebShop shop, IConfigurationReader configuration, FrontReader reader)
    : IQueryHandler<PreviewFrontQuery, FrontPreviewResponse>
{
    public async Task<Result<FrontPreviewResponse>> HandleAsync(PreviewFrontQuery query, CancellationToken ct)
    {
        var themes = await configuration.GetDraftItemsAsync(query.DraftId, ThemeSection.SectionName, ct);
        var pages = await configuration.GetDraftItemsAsync(query.DraftId, PagesSection.SectionName, ct);
        var events = await configuration.GetDraftItemsAsync(query.DraftId, EventsSection.SectionName, ct);
        if (themes is null || pages is null || events is null)
        {
            return Error.NotFound("This draft does not exist or is closed.");
        }

        var seen = new Dictionary<string, JsonObject>(pages);
        if (reader.FindEventHome(events) is { } eventHome)
        {
            seen[PageDefinition.HomeKey] = eventHome;
        }

        var shown = new List<FrontPageResponse>();
        foreach (var (key, page) in seen.Where(p => !PageDefinition.Check(p.Key, p.Value).Any()))
        {
            shown.Add(await reader.ReadPageAsync(key, page, ct));
        }

        return new FrontPreviewResponse(await reader.ReadAsync(themes, pages, events, await shop.IsOpenAsync(ct), ct), shown);
    }
}
