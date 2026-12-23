using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products.AddVariants;

internal sealed class AddVariantsCommandHandler(IProductRepository products, IUnitOfWork unitOfWork, ICurrentAccess access, Currency currency)
    : ICommandHandler<AddVariantsCommand, ProductResponse>
{
    public async Task<Result<ProductResponse>> HandleAsync(AddVariantsCommand command, CancellationToken ct)
    {
        if (await products.LockAsync(command.ProductId, ct) is not { } product)
        {
            return ProductErrors.ProductNotFound;
        }

        var added = product.AddVariants(
            command.Options, command.Price, await products.GetSkusLikeAsync(product.Sku, ct), currency);
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        return await unitOfWork.SaveProductAsync(product, ct) is { } error ? error : ProductResponse.From(product, access.Get());
    }
}
