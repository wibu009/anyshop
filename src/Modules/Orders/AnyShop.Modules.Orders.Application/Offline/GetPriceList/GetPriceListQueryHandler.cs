using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;

namespace AnyShop.Modules.Orders.Application.Offline.GetPriceList;

internal sealed class GetPriceListQueryHandler(
    IOfflineRepository offline, ICatalog catalog, IInventory inventory, ISettings settings, ICurrentAccess access, TimeProvider clock)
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
        return new TillState(till.Status.ToString(), till.Name, new PriceList(
            till.Prefix, till.LocationId, now, now.AddHours((double)await settings.GetAsync(OrderSettings.OfflineHours, ct)),
            await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
            Math.Min(await settings.GetAsync(OrderSettings.MaxDiscountPercent, ct), access.Get().MaxDiscountPercent),
            await settings.GetAsync(OrderSettings.DiscountReasonRequired, ct), (int)await settings.GetAsync(OrderSettings.ReturnDays, ct),
            await settings.GetAsync(OrderSettings.ReceiptHeader, ct), await settings.GetAsync(OrderSettings.ReceiptFooter, ct),
            await settings.GetAsync(OrderSettings.ReceiptPaper, ct),
            [
                .. (await catalog.GetAllAsync(ct)).Select(v => new PriceListItem(v.Variant.Id, v.Variant.ProductName, v.Variant.Options, v.Variant.Sku, v.Barcode,
                    v.Variant.Price, v.Variant.TaxRate, v.Variant.HasSerials, v.Variant.IsArchived)),
            ],
            [.. (await inventory.GetFreeUnitsAsync(till.LocationId, ct)).Select(u => new PriceListPiece(u.VariantId, u.Serial, u.Price))]));
    }
}
