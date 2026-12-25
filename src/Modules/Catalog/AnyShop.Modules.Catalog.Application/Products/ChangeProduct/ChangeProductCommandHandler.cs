using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeProduct;

internal sealed class ChangeProductCommandHandler(IProductRepository products, IMediaLibrary media, IReadDb db, IUnitOfWork unitOfWork, ICurrentAccess access, ISettings settings, TimeProvider clock)
    : ICommandHandler<ChangeProductCommand, ProductResponse>
{
    private const int MaxImages = 12;

    public async Task<Result<ProductResponse>> HandleAsync(ChangeProductCommand command, CancellationToken ct)
    {
        if (command.CategoryId is not null)
        {
            // Nobody removes the category in the meantime.
            await unitOfWork.LockAsync(CategoryLock.Key, ct);
        }

        var checks = new InputChecks();
        var images = (command.ImageIds ?? []).Distinct().ToList();
        checks.That(images.Count <= MaxImages, "imageIds", $"A product can have at most {MaxImages} pictures.");
        checks.That(await media.ExistAsync(images, ct), "imageIds", "One of the pictures is not in the media library.");
        checks.That(command.CategoryId is null || await db.Query<Category>().AnyAsync(c => c.Id == command.CategoryId, ct), "categoryId", "This category does not exist any more.");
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

        if (command.IsOnline && product.Type.IsIngredient)
        {
            return ProductErrors.IngredientOnline;
        }

        if (command.ExpectedOn != product.ExpectedOn && command.ExpectedOn < (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow()))
        {
            return Error.InvalidField("expectedOn", "This day is over. Choose one that is still to come.");
        }

        var offered = product.OfferBefore(command.PreorderMost, command.ExpectedOn);
        if (!offered.IsSuccess)
        {
            return offered.Error;
        }

        product.Change(name, description, command.IsOnline, images);
        product.PutInto(command.CategoryId);
        return ProductResponse.From(product, access.Get());
    }
}
