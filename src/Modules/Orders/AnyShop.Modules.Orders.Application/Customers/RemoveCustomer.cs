using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.RemoveContact;
using AnyShop.Modules.Orders.Application.Repairs;
using AnyShop.Modules.Orders.Domain.Customers;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Somebody wants to be forgotten. Name, phone number and address go everywhere, and the orders and amounts stay (rule 10.2).</summary>
[Requires(Permission.ViewContacts)]
[Confirmed]
[PausedInEmergency]
public sealed record RemoveCustomerCommand(Guid CustomerId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"customer:{CustomerId}";
}

internal sealed class RemoveCustomerCommandHandler(ICustomerRepository customers, ContactRemover remover, RepairForgetter repairs, ICurrentAccess access, IAuditLog audit, TimeProvider clock) : ICommandHandler<RemoveCustomerCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RemoveCustomerCommand command, CancellationToken ct)
    {
        // Otherwise a part of the orders would keep the details, and nobody would notice.
        if (access.Get().LocationIds is not null)
        {
            return CustomerErrors.OtherLocations;
        }

        if (await customers.LockAsync(command.CustomerId, ct) is not { } customer)
        {
            return CustomerErrors.NotFound;
        }

        if (await customers.GetDueAsync(customer.Id, ct) > 0)
        {
            return CustomerErrors.StillOwes;
        }

        foreach (var orderId in await customers.GetOrdersAsync(customer, ct))
        {
            var removed = await remover.RemoveAsync(orderId, ct);
            if (!removed.IsSuccess)
            {
                return removed.Error;
            }
        }

        var forgotten = await repairs.ForgetAllAsync(customer.PhoneKey, ct);
        if (!forgotten.IsSuccess)
        {
            return forgotten.Error;
        }

        await customers.ForgetReasonsAsync(customer.Id, ct);
        customer.Remove(clock.GetUtcNow());
        audit.Record(new AuditEvent("customer.removed", "Customer", customer.Id.ToString(), "Removed the personal details of a customer"));
        return customer.Id;
    }
}
