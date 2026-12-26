using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Groups of customers with prices of their own (rule 2.18).</summary>
[Requires(Permission.ManageProducts, Permission.ManageCustomers)]
public sealed record GetCustomerGroupsQuery : IQuery<IReadOnlyList<CustomerGroupResponse>>;

/// <param name="Percent">What they pay less for everything that has no price of its own for them.</param>
public sealed record CustomerGroupResponse(Guid Id, string Name, decimal Percent, int Customers);

/// <summary>Adds a group, or changes one. It is a decision about prices, so it needs the permission for them.</summary>
[Requires(Permission.ManageProducts)]
[PausedInEmergency(ExceptOwner = true)]
public sealed record SaveCustomerGroupCommand(Guid Id, string? Name, decimal? Percent) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => IPriceGroups.LockKey;
}

/// <summary>Its customers pay normal prices again.</summary>
[Requires(Permission.ManageProducts)]
[PausedInEmergency(ExceptOwner = true)]
public sealed record RemoveCustomerGroupCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => IPriceGroups.LockKey;
}

internal sealed class GetCustomerGroupsQueryHandler(IReadDb db) : IQueryHandler<GetCustomerGroupsQuery, IReadOnlyList<CustomerGroupResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerGroupResponse>>> HandleAsync(GetCustomerGroupsQuery query, CancellationToken ct) =>
        await db.Query<CustomerGroup>().OrderBy(g => g.Name).Select(g => new CustomerGroupResponse(g.Id, g.Name, g.Percent, db.Query<Customer>().Count(c => c.GroupId == g.Id))).ToListAsync(ct);
}

internal sealed class SaveCustomerGroupCommandHandler(ICustomerGroupRepository groups, IReadDb db, IAuditLog audit) : ICommandHandler<SaveCustomerGroupCommand, Guid>
{
    private const int Most = 50;

    public async Task<Result<Guid>> HandleAsync(SaveCustomerGroupCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var name = checks.Text(command.Name, "name", "The name", 60);
        checks.That(command.Percent is null or (>= 0 and < 100) && decimal.Round(command.Percent ?? 0, 2) == (command.Percent ?? 0), "percent", "Enter 0 to 99.99 percent.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var others = await db.Query<CustomerGroup>().Where(g => g.Id != command.Id).Select(g => g.Name).ToListAsync(ct);
        if (others.Exists(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
        {
            return CustomerErrors.GroupTaken;
        }

        var (group, percent) = (await groups.FindAsync(command.Id, ct), command.Percent ?? 0);
        if (group is null && others.Count >= Most)
        {
            return CustomerErrors.TooManyGroups(Most);
        }

        var before = group is null ? null : new { group.Name, group.Percent };
        if (group is null)
        {
            groups.Add(CustomerGroup.Create(command.Id, name, percent));
        }
        else
        {
            group.Change(name, percent);
        }

        audit.Record(new AuditEvent("customer-group.changed", "CustomerGroup", command.Id.ToString(), $"Changed the group of customers \"{name}\"") { Before = before, After = new { Name = name, Percent = percent } });
        return command.Id;
    }
}

internal sealed class RemoveCustomerGroupCommandHandler(ICustomerGroupRepository groups, IAuditLog audit) : ICommandHandler<RemoveCustomerGroupCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RemoveCustomerGroupCommand command, CancellationToken ct)
    {
        // Gone already is as good.
        if (await groups.FindAsync(command.Id, ct) is { } group)
        {
            groups.Remove(group);
            audit.Record(new AuditEvent("customer-group.removed", "CustomerGroup", group.Id.ToString(), $"Removed the group of customers \"{group.Name}\"") { Before = new { group.Name, group.Percent } });
        }

        return command.Id;
    }
}

/// <summary>Which prices somebody gets.</summary>
internal sealed class PriceGroups(IReadDb db) : IPriceGroups
{
    public async Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => ids.Count == 0 || await db.Query<CustomerGroup>().CountAsync(g => ids.Contains(g.Id), ct) == ids.Count;

    public Task<PriceGroup?> OfCustomerAsync(Guid? customerId, CancellationToken ct) => customerId is null ? Task.FromResult<PriceGroup?>(null)
        : FindAsync(db.Query<Customer>().Where(c => c.Id == customerId), ct);

    /// <param name="phoneKey">Only from somebody of the shop. A stranger could type the number of a reseller.</param>
    public Task<PriceGroup?> OfPhoneAsync(string? phoneKey, CancellationToken ct) => string.IsNullOrEmpty(phoneKey) ? Task.FromResult<PriceGroup?>(null)
        : FindAsync(db.Query<Customer>().Where(c => c.PhoneKey == phoneKey), ct);

    /// <summary>Whoever brings something of this order back. The phone number of an order in the web shop proves nothing, but the account does.</summary>
    public async Task<PriceGroup?> OfOrderAsync(Order order, CancellationToken ct) => order is { Channel: OrderChannel.Online, Source: not OrderSource.Web }
        ? await OfPhoneAsync(await db.Query<OrderContact>().Where(c => c.OrderId == order.Id && c.RemovedAt == null).Select(c => c.PhoneKey).SingleOrDefaultAsync(ct), ct)
        : await OfCustomerAsync(order.CustomerId ?? await db.Query<ShopAccount>().Where(a => a.Id == order.AccountId).Select(a => a.CustomerId).SingleOrDefaultAsync(ct), ct);

    private Task<PriceGroup?> FindAsync(IQueryable<Customer> customers, CancellationToken ct) =>
        customers.Where(c => c.RemovedAt == null).Join(db.Query<CustomerGroup>(), c => c.GroupId, g => g.Id, (c, g) => new PriceGroup(g.Id, g.Percent)).SingleOrDefaultAsync(ct);
}
