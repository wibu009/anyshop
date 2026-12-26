using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Adds a customer, or changes one. Whoever sells can add one; the rest needs more.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
/// <param name="GroupId">Whose prices they pay (rule 2.18). Empty for the normal ones.</param>
/// <param name="CreditLimit">How much this person may owe. Empty for a new customer who pays at once.</param>
[Requires(Permission.Sell, Permission.ManageCustomers)]
public sealed record SaveCustomerCommand(Guid Id, string? Name, string? Phone, string? Note = null, decimal? CreditLimit = null, Guid? GroupId = null) : ICommand<Guid>, ITransactionalCommand
{
    // Two people can add the same phone number at the same moment.
    string ITransactionalCommand.LockKey => "customers";
}

internal sealed class SaveCustomerCommandHandler(ICustomerRepository customers, PriceGroups groups, IReadDb db, IUnitOfWork unitOfWork, IEmergency emergency, ICurrentAccess access, IAuditLog audit, Currency currency, TimeProvider clock) : ICommandHandler<SaveCustomerCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SaveCustomerCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var name = checks.Text(command.Name, "name", "The name", 100);
        var phone = checks.Text(command.Phone, "phone", "The phone number", 20);
        checks.That(PhoneNumber.IsValid(phone), "phone", "This is not a phone number.");
        var note = checks.OptionalText(command.Note, "note", "The note", 500);
        if (command.CreditLimit is not null)
        {
            currency.CheckUnitAmount(checks, command.CreditLimit, "creditLimit", "The limit");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var key = OrderContact.KeyOf(phone);
        var mayManage = access.Get().Has(Permission.ManageCustomers);
        if (command.GroupId is not null)
        {
            // Nobody removes the group in the meantime.
            await unitOfWork.LockAsync(IPriceGroups.LockKey, ct);
        }

        var existing = await customers.LockAsync(command.Id, ct);
        if (existing is null && await customers.ExistsAsync(command.Id, ct))
        {
            return CustomerErrors.NotFound;
        }

        var (oldLimit, limit) = (existing?.CreditLimit ?? 0, command.CreditLimit ?? existing?.CreditLimit ?? 0);
        // The answer to the first try got lost.
        if (existing is not null && (existing.Name, existing.Phone, existing.Note, existing.CreditLimit, existing.GroupId) == (name, phone, note, limit, command.GroupId))
        {
            return existing.Id;
        }

        if (!mayManage && (existing is not null || limit > 0 || note is not null || command.GroupId is not null))
        {
            return AccessErrors.NotAllowed;
        }

        var oldGroup = existing?.GroupId;
        if ((limit > oldLimit || (command.GroupId is not null && command.GroupId != oldGroup)) && await emergency.IsStoppedAsync(ct))
        {
            // Goods on credit and at a lower price are money that leaves the shop.
            return AccessErrors.Stopped;
        }

        if (command.GroupId is { } groupId && !await groups.ExistAsync([groupId], ct))
        {
            return CustomerErrors.GroupNotFound;
        }

        if (await db.Query<Customer>().AnyAsync(c => c.PhoneKey == key && c.RemovedAt == null && c.Id != command.Id, ct))
        {
            return CustomerErrors.PhoneTaken;
        }

        if (existing is null)
        {
            customers.Add(Customer.Create(command.Id, name, phone, key, note, limit, command.GroupId, access.Get().Actor, clock.GetUtcNow()));
        }
        else
        {
            existing.Change(name, phone, key, note, limit, command.GroupId);
        }

        if (oldLimit != limit)
        {
            // It is money that the shop may lose. The log names nobody, because it stays when the customer asks to be forgotten.
            audit.Record(new AuditEvent("customer.limit", "Customer", command.Id.ToString(), "Changed how much a customer may owe") { Before = new { CreditLimit = oldLimit }, After = new { CreditLimit = limit } });
        }

        if (oldGroup != command.GroupId)
        {
            audit.Record(new AuditEvent("customer.group", "Customer", command.Id.ToString(), "Changed whose prices a customer pays") { Before = new { GroupId = oldGroup }, After = new { command.GroupId } });
        }

        return command.Id;
    }
}
