using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Shop.GetShop;

internal sealed class GetShopQueryHandler(ISettings settings, Currency currency) : IQueryHandler<GetShopQuery, ShopResponse>
{
    public async Task<Result<ShopResponse>> HandleAsync(GetShopQuery query, CancellationToken ct) =>
        new ShopResponse(await settings.GetAsync(ShopSettings.Name, ct), currency.Code, currency.Decimals,
            await settings.GetAsync(ShopSettings.NumberFormat, ct), await settings.GetAsync(ShopSettings.CurrencyDisplay, ct));
}
