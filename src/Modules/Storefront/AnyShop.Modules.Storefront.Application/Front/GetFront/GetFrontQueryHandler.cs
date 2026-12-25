using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Front.GetFront;

internal sealed class GetFrontQueryHandler(IWebShop shop, IConfigurationReader configuration, FrontReader reader) : IQueryHandler<GetFrontQuery, FrontResponse>
{
    private static readonly Dictionary<string, JsonObject> Nothing = [];

    public async Task<Result<FrontResponse>> HandleAsync(GetFrontQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return query.ForOrder
                ? await reader.ReadAsync(await configuration.GetItemsAsync(ThemeSection.SectionName, ct), Nothing, Nothing, shown: null, isOpen: false, ct) with { IsOnlyForOrders = true }
                : FrontErrors.Closed;
        }

        var events = await configuration.GetItemsAsync(EventsSection.SectionName, ct);
        return await reader.ReadAsync(await configuration.GetItemsAsync(ThemeSection.SectionName, ct), await configuration.GetItemsAsync(PagesSection.SectionName, ct), events,
            reader.FindEvent(events), await shop.IsOpenAsync(ct), ct);
    }
}
