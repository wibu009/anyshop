using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products;

internal static class SavingProducts
{
    /// <summary>The database decides whether SKUs and barcodes are free, so two requests at once cannot both pass.</summary>
    /// <returns>Why it was refused, or null.</returns>
    public static async Task<Error?> SaveProductAsync(this IUnitOfWork unitOfWork, Product product, CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return null;
        }
        catch (UniqueConstraintException e) when (e.Constraint is UniqueConstraints.Sku or UniqueConstraints.Barcode)
        {
            return e.Constraint == UniqueConstraints.Sku ? ProductErrors.SkuTaken(product) : ProductErrors.BarcodeTaken;
        }
    }
}
