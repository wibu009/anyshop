using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Suppliers.CreateSupplier;

internal sealed class CreateSupplierCommandHandler(ISupplierRepository suppliers, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateSupplierCommand, SupplierResponse>
{
    public async Task<Result<SupplierResponse>> HandleAsync(CreateSupplierCommand command, CancellationToken ct)
    {
        var supplier = Supplier.Create(command.Name, command.Phone, command.Note);
        if (!supplier.IsSuccess)
        {
            return supplier.Error;
        }

        suppliers.Add(supplier.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return SupplierResponse.From(supplier.Value);
    }
}
