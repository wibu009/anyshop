using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeBarcode;

internal sealed class ChangeBarcodeCommandHandler(IProductRepository products, IUnitOfWork unitOfWork, ICurrentAccess access)
    : ICommandHandler<ChangeBarcodeCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ChangeBarcodeCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var barcode = Variant.ReadBarcode(command.Barcode, checks);
        if (checks.Error is { } invalid)
        {
            return invalid;
        }

        if ((await products.LockVariantsAsync([command.VariantId], ct)).SingleOrDefault() is not { } variant)
        {
            return ProductErrors.VariantNotFound;
        }

        variant.ChangeBarcode(barcode);
        return await unitOfWork.SaveProductAsync(variant.Product, ct) is { } error ? error : VariantResponse.From(variant, access.Get());
    }
}
