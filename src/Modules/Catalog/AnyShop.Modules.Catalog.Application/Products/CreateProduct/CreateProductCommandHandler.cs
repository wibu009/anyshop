using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products.CreateProduct;

internal sealed class CreateProductCommandHandler(
    IProductTypeRepository types, IProductRepository products, IUnitOfWork unitOfWork, Currency currency)
    : ICommandHandler<CreateProductCommand, ProductResponse>
{
    public async Task<Result<ProductResponse>> HandleAsync(CreateProductCommand command, CancellationToken ct)
    {
        if (await types.FindAsync(command.ProductTypeId, ct) is not { } type)
        {
            return ProductTypeErrors.NotChosen;
        }

        var product = Product.Create(type, command.Name, command.Attributes, command.Sku, command.Price, currency);
        if (!product.IsSuccess)
        {
            return product.Error;
        }

        products.Add(product.Value);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.Sku)
        {
            return ProductErrors.SkuTaken(product.Value.Variants.Single().Sku);
        }

        return ProductResponse.From(product.Value);
    }
}
