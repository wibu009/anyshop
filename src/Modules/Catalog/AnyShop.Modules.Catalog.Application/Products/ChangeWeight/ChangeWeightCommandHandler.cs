using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products.ChangeWeight;

internal sealed class ChangeWeightCommandHandler(IProductRepository products, ICurrentAccess access) : ICommandHandler<ChangeWeightCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ChangeWeightCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        Variant.CheckWeight(command.Weight, checks);
        if (checks.Error is { } invalid)
        {
            return invalid;
        }

        if ((await products.LockVariantsAsync([command.VariantId], ct)).SingleOrDefault() is not { } variant)
        {
            return ProductErrors.VariantNotFound;
        }

        variant.ChangeWeight(command.Weight);
        return VariantResponse.From(variant, access.Get());
    }
}
