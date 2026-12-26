using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Domain.Offline;

namespace AnyShop.Modules.Orders.Application.Offline.GetPriceList;

internal sealed class GetPriceListQueryHandler(
    IOfflineRepository offline, ICatalog catalog, IInventory inventory, ShopRules rules, ISettings settings, IPayoutAccount payout, ICurrentAccess access, TimeProvider clock, IPriceList prices)
    : IQueryHandler<GetPriceListQuery, TillState>
{
    public async Task<Result<TillState>> HandleAsync(GetPriceListQuery query, CancellationToken ct)
    {
        if (await offline.FindTillAsync(query.TillId, ct) is not { } till)
        {
            return OfflineErrors.TillNotFound;
        }

        var location = await inventory.CheckLocationAsync(till.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (till.Status != TillStatus.Allowed)
        {
            return new TillState(till.Status.ToString(), till.Name, PriceList: null);
        }

        var now = clock.GetUtcNow();
        // What is on the shelf there. A till without a connection knows neither groups nor quantities (rule 2.18).
        var goods = await catalog.GetAllAsync(ct);
        var shelf = await prices.GetAsync([.. goods.Select(v => new PricedQuantity(v.Variant, 0))], new PricePlace(till.LocationId), ct);
        var goodUntil = now.AddHours((double)await settings.GetAsync(OrderSettings.OfflineHours, ct));
        return new TillState(till.Status.ToString(), till.Name, new PriceList(
            till.Prefix, till.LocationId, now, goodUntil,
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            Math.Min(await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), access.Get().MaxDiscountPercent),
            await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct), await GetReturnEndsAsync(now, goodUntil, ct),
            string.Join('\n', new[] { await settings.GetAsync(OrderSettings.ReceiptHeader, ct), (await inventory.GetPlaceAsync(till.LocationId, ct)).Address }.Where(t => !string.IsNullOrEmpty(t))), await settings.GetAsync(OrderSettings.ReceiptFooter, ct),
            await settings.GetAsync(OrderSettings.ReceiptPaper, ct),
            [
                .. goods.Where(v => !v.Variant.IsIngredient).Select(v => new PriceListItem(v.Variant.Id, v.Variant.ProductName, v.Variant.Options, v.Variant.Sku, v.Barcode,
                    shelf[v.Variant.Id], v.Variant.TaxRate, v.Variant.HasSerials, v.Variant.IsArchived, v.Variant.ProductId, v.Variant.Kind, v.Variant.Extras, v.Variant.HasStock, v.Variant.Unit, v.Variant.IsBundle)),
            ],
            [.. (await inventory.GetFreeUnitsAsync(till.LocationId, ct)).Select(u => new PriceListPiece(u.VariantId, u.Serial, u.Price))],
            [.. (await rules.GetAsync(ct)).Where(r => r.Coupon is null).Select(r => new PriceListRule(r.Key, RuleFile.Write(r)))], (int)await settings.GetAsync(ShopFormat.DayStart, ct),
            CounterPayments.MayTakeTransfers.Check(access.Get()) is null ? await payout.GetAsync(ct) : null,
            await settings.GetAsync(OrderSettings.ScaleLabels, ct)));
    }

    private async Task<IReadOnlyList<ReturnEnd>> GetReturnEndsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var days = (int)await settings.GetAsync(OrderSettings.ReturnDays, ct);
        if (days == 0)
        {
            return [];
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var ends = new List<ReturnEnd>();
        for (var day = calendar.DayOf(from); day <= calendar.DayOf(to); day = day.AddDays(1))
        {
            ends.Add(new ReturnEnd(calendar.StartOf(day.AddDays(1)), calendar.EndAfter(calendar.StartOf(day), days)));
        }

        return ends;
    }
}
