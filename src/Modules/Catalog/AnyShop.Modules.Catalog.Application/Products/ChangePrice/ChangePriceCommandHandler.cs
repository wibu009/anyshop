using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Catalog.Application.Products.ChangePrice;

internal sealed class ChangePriceCommandHandler(IProductRepository products, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentAccess access)
    : ICommandHandler<ChangePriceCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ChangePriceCommand command, CancellationToken ct)
    {
        // Locked, so the audit log shows the price that this change really replaced.
        if ((await products.LockVariantsAsync([command.VariantId], ct)).SingleOrDefault() is not { } variant)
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
        return VariantResponse.From(variant, access.Get());
    }
}
