using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Application.ProductTypes.CreateProductType;

internal sealed class CreateProductTypeCommandHandler(IProductTypeRepository types, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductTypeCommand, ProductTypeResponse>
{
    public async Task<Result<ProductTypeResponse>> HandleAsync(CreateProductTypeCommand command, CancellationToken ct)
    {
        var type = ProductType.Create(command.Name, command.Attributes);
        if (!type.IsSuccess)
        {
            return type.Error;
        }

        types.Add(type.Value);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.TypeName)
        {
            return ProductTypeErrors.NameTaken(type.Value.Name);
        }

        return ProductTypeResponse.From(type.Value);
    }
}
