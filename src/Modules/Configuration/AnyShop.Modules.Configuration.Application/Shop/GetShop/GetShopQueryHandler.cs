using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Shop.GetShop;

internal sealed class GetShopQueryHandler(ISettings settings, IOpenGiftCards giftCards, Currency currency, IOpenRepairs repairs) : IQueryHandler<GetShopQuery, ShopResponse>
{
    public async Task<Result<ShopResponse>> HandleAsync(GetShopQuery query, CancellationToken ct)
    {
        var sellsGiftCards = await settings.GetAsync(ShopFormat.UsesGiftCards, ct);
        var takesRepairs = await settings.GetAsync(ShopFormat.UsesRepairs, ct);
        return new ShopResponse(await settings.GetAsync(ShopFormat.Name, ct), currency.Code, currency.Decimals,
            await settings.GetAsync(ShopFormat.NumberFormat, ct), await settings.GetAsync(ShopFormat.CurrencyDisplay, ct),
            await settings.GetAsync(ShopFormat.TimeZone, ct), await settings.GetAsync(ShopFormat.UsesMakingList, ct),
            await settings.GetAsync(ShopFormat.UsesTableCodes, ct), sellsGiftCards, sellsGiftCards || await giftCards.AnyAsync(ct), takesRepairs, takesRepairs || await repairs.AnyAsync(ct), await settings.GetAsync(ShopFormat.UsesAccounts, ct), await settings.GetAsync(ShopFormat.UsesReviews, ct));
    }
}
