using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Catalog.Application.Products.ArchiveVariant;

internal sealed class ArchiveVariantCommandHandler(IProductRepository products, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentAccess access)
    : ICommandHandler<ArchiveVariantCommand, VariantResponse>
{
    public async Task<Result<VariantResponse>> HandleAsync(ArchiveVariantCommand command, CancellationToken ct)
    {
        if ((await products.LockVariantsAsync([command.VariantId], ct)).SingleOrDefault() is not { } variant)
        {
            return ProductErrors.VariantNotFound;
        }

        if (variant.IsArchived != command.IsArchived)
        {
            if (command.IsArchived)
            {
                variant.Archive();
            }
            else
            {
                variant.Restore();
            }

            var (action, verb) = command.IsArchived ? ("variant.archived", "Archived") : ("variant.restored", "Brought back");
            audit.Record(new AuditEvent(action, "Variant", variant.Id.ToString(), $"{verb} {variant.Sku}"));
        }

        return await unitOfWork.SaveProductAsync(variant.Product, ct) is { } error ? error : VariantResponse.From(variant, access.Get());
    }
}
