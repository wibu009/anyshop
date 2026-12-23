using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

internal sealed class ChangePriceCommandHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangePriceCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ChangePriceCommand command, CancellationToken ct)
    {
        if (await products.FindVariantAsync(command.VariantId, ct) is not { } variant)
        {
            return ProductErrors.VariantNotFound;
        }

        variant.ChangePrice(command.Price!.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return VariantResponse.From(variant);
    }
}
