using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Front.GetFrontPage;

internal sealed class GetFrontPageQueryHandler(IWebShop shop, IConfigurationReader configuration, FrontReader reader)
    : IQueryHandler<GetFrontPageQuery, FrontPageResponse>
{
    public async Task<Result<FrontPageResponse>> HandleAsync(GetFrontPageQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return FrontErrors.Closed;
        }

        return (await configuration.GetItemsAsync(PagesSection.SectionName, ct)).GetValueOrDefault(query.Key) is { } page
            ? await reader.ReadPageAsync(query.Key, page, ct)
            : FrontErrors.PageNotFound;
    }
}
