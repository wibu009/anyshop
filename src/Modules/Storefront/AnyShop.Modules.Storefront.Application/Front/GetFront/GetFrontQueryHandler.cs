using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Front.GetFront;

internal sealed class GetFrontQueryHandler(IWebShop shop, IConfigurationReader configuration, FrontReader reader) : IQueryHandler<GetFrontQuery, FrontResponse>
{
    public async Task<Result<FrontResponse>> HandleAsync(GetFrontQuery query, CancellationToken ct) => await shop.IsVisibleAsync(ct)
        ? await reader.ReadAsync(await configuration.GetItemsAsync(ThemeSection.SectionName, ct), await configuration.GetItemsAsync(PagesSection.SectionName, ct),
            await configuration.GetItemsAsync(EventsSection.SectionName, ct), await shop.IsOpenAsync(ct), ct)
        : FrontErrors.Closed;
}
