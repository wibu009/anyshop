using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

internal sealed class ChangePriceCommandHandler(IProductRepository products, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangePriceCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ChangePriceCommand command, CancellationToken ct)
    {
        if (await products.FindVariantAsync(command.VariantId, ct) is not { } variant)
        {
            return ProductErrors.VariantNotFound;
        }

        var before = variant.Price;
        variant.ChangePrice(command.Price!.Value);
        if (variant.Price != before)
        {
            audit.Record(new AuditEvent("price.changed", "Variant", variant.Id.ToString(),
                $"Changed the price of {variant.Sku} from {DecimalText.Format(before)} to {DecimalText.Format(variant.Price)}")
            {
                Before = new { Price = before }, After = new { variant.Price },
            });
        }

        await unitOfWork.SaveChangesAsync(ct);
        return VariantResponse.From(variant);
    }
}
