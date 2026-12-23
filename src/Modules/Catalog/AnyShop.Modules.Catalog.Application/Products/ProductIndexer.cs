using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products;

/// <summary>Gives products from before the web shop their address and what they are found by.</summary>
internal sealed class ProductIndexer(IProductRepository products, IUnitOfWork unitOfWork) : IStartupTask
{
    public async Task RunAsync(CancellationToken ct)
    {
        while (await products.GetWithoutSlugAsync(200, ct) is { Count: > 0 } batch)
        {
            foreach (var product in batch)
            {
                product.SetSlug(await products.FindFreeSlugAsync(product.Name, ct));
                await unitOfWork.SaveChangesAsync(ct);
            }
        }
    }
}
