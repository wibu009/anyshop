using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application;

internal sealed class ShopEvents(IConfigurationReader configuration) : IShopEvents
{
    private static readonly Sale None = new(IsOnlyOnline: false, []);

    public async Task<Sale> GetSaleAsync(DateTimeOffset at, CancellationToken ct)
    {
        if (EventDefinition.FindCurrent(await configuration.GetItemsAsync(EventsSection.SectionName, ct), at) is not { } shopEvent)
        {
            return None;
        }

        var item = EventDefinition.CompleteOwn(shopEvent);
        return new Sale(item[EventDefinition.WhereField]!.ToString() == EventDefinition.OnlyOnline,
        [
            .. item[EventDefinition.PricesField]!.AsArray().OfType<JsonObject>().Select(offer => offer[EventDefinition.ForField]!.ToString() switch
            {
                EventDefinition.ForKind => new Offer(offer[EventDefinition.ForKind]!.ToString(), null, offer["percent"]!.GetValue<decimal>()),
                EventDefinition.ForProduct => new Offer(null, Guid.Parse(offer[EventDefinition.ForProduct]!.ToString()), offer["percent"]!.GetValue<decimal>()),
                _ => new Offer(null, null, offer["percent"]!.GetValue<decimal>()),
            }),
        ]);
    }
}
