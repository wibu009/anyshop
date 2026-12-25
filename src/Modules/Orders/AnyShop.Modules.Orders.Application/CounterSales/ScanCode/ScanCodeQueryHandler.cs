using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales.ScanCode;

internal sealed class ScanCodeQueryHandler(ICatalog catalog, IInventory inventory, ISettings settings) : IQueryHandler<ScanCodeQuery, ScanResponse>
{
    public async Task<Result<ScanResponse>> HandleAsync(ScanCodeQuery query, CancellationToken ct)
    {
        var checks = new InputChecks();
        var code = checks.Text(query.Code, "code", "The code", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var location = await inventory.CheckLocationAsync(query.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        // A product with exactly this barcode is always right.
        var variant = await catalog.FindByCodeAsync(code, ct);
        var label = variant is null ? ScaleLabel.Read(code, await settings.GetAsync(OrderSettings.ScaleLabels, ct)) : null;
        variant ??= label is null ? null : await catalog.FindByCodeAsync(label.Product, ct);
        if (variant is not null)
        {
            if (variant.IsIngredient)
            {
                return SaleErrors.IsIngredient(variant);
            }

            if (label is not null && variant.Unit != UnitOfMeasure.Kilogram)
            {
                return SaleErrors.NotByWeight(variant.Label);
            }

            return new ScanResponse(
                variant.Id, variant.ProductName, variant.Options, variant.Sku, variant.CounterPrice, Serial: null, variant.HasSerials, label?.Kilograms);
        }

        if (await inventory.FindUnitAsync(query.LocationId, code, ct) is not { } unit)
        {
            return SaleErrors.NothingFound;
        }

        var found = (await catalog.GetVariantsAsync([unit.VariantId], ct)).Value[unit.VariantId];
        return new ScanResponse(
            found.Id, found.ProductName, found.Options, found.Sku, unit.Price ?? found.CounterPrice, unit.Serial, NeedsSerial: false);
    }
}
