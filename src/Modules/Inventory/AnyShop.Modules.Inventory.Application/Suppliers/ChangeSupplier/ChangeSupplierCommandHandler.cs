using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Suppliers.ChangeSupplier;

internal sealed class ChangeSupplierCommandHandler(ISupplierRepository suppliers, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangeSupplierCommand, SupplierResponse>
{
    public async Task<Result<SupplierResponse>> HandleAsync(ChangeSupplierCommand command, CancellationToken ct)
    {
        if (await suppliers.FindAsync(command.Id, ct) is not { } supplier)
        {
            return SupplierErrors.NotFound;
        }

        var changed = supplier.Change(command.Name, command.Phone, command.Note, command.IsArchived);
        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return SupplierResponse.From(supplier);
    }
}
