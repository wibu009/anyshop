using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products.CreateProduct;

internal sealed class CreateProductCommandHandler(
    IProductTypeRepository types, IProductRepository products, IReadDb db, IUnitOfWork unitOfWork, ICurrentAccess access, Currency currency)
    : ICommandHandler<CreateProductCommand, ProductResponse>
{
    public async Task<Result<ProductResponse>> HandleAsync(CreateProductCommand command, CancellationToken ct)
    {
        if (command.CategoryId is not null)
        {
            // Nobody removes the category in the meantime.
            await unitOfWork.LockAsync(CategoryLock.Key, ct);
        }

        // Locked, so a configuration published at the same moment cannot change the attributes under this product.
        if (await types.LockAsync(command.ProductTypeId, ct) is not { } type)
        {
            return ProductTypeErrors.NotChosen;
        }

        var product = Product.Create(
            type, command.Name, command.Attributes, command.Options, command.Sku, command.Barcode, command.Price, currency);
        if (!product.IsSuccess)
        {
            return product.Error;
        }

        if (command.CategoryId is { } categoryId)
        {
            if (!await db.Query<Category>().AnyAsync(c => c.Id == categoryId, ct))
            {
                return CategoryLock.Unknown;
            }

            product.Value.PutInto(categoryId);
        }

        // Two new products with the same name take turns here, so they get different addresses.
        await unitOfWork.LockAsync("product-slug", ct);
        product.Value.SetSlug(await products.FindFreeSlugAsync(product.Value.Name, ct));
        products.Add(product.Value);
        return await unitOfWork.SaveProductAsync(product.Value, ct) is { } error ? error : ProductResponse.From(product.Value, access.Get());
    }
}
