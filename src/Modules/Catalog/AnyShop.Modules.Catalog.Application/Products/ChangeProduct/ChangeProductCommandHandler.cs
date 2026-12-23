using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeProduct;

internal sealed class ChangeProductCommandHandler(IProductRepository products, IMediaLibrary media, ICurrentAccess access)
    : ICommandHandler<ChangeProductCommand, ProductResponse>
{
    private const int MaxImages = 12;

    public async Task<Result<ProductResponse>> HandleAsync(ChangeProductCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var images = (command.ImageIds ?? []).Distinct().ToList();
        checks.That(images.Count <= MaxImages, "imageIds", $"A product can have at most {MaxImages} pictures.");
        checks.That(await media.ExistAsync(images, ct), "imageIds", "One of the pictures is not in the media library.");
        var name = checks.Text(command.Name, "name", "Name", 200);
        var description = checks.OptionalText(command.Description, "description", "The description", 5000) ?? "";
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await products.LockAsync(command.Id, ct) is not { } product)
        {
            return ProductErrors.ProductNotFound;
        }

        product.Change(name, description, command.IsOnline, images);
        return ProductResponse.From(product, access.Get());
    }
}
