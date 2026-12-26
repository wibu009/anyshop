using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>Removes the personal details of a repair that is over. What was repaired stays (rule 10.2).</summary>
[Requires(Permission.ViewContacts)]
[Confirmed]
[PausedInEmergency]
public sealed record ForgetRepairCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

internal sealed class ForgetRepairCommandHandler(RepairDesk desk, RepairForgetter forgetter) : ICommandHandler<ForgetRepairCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ForgetRepairCommand command, CancellationToken ct)
    {
        var repair = await desk.LockAsync(command.Id, ct);
        if (!repair.IsSuccess)
        {
            return repair.Error;
        }

        var forgotten = forgetter.Forget(repair.Value);
        return forgotten.IsSuccess ? command.Id : forgotten.Error;
    }
}

internal sealed class RepairForgetter(IRepairRepository repairs, IReadDb db, IAuditLog audit, TimeProvider clock)
{
    public Result Forget(Repair repair)
    {
        var forgotten = repair.Forget(clock.GetUtcNow());
        if (forgotten.IsSuccess)
        {
            audit.Record(new AuditEvent("contact.removed", "Repair", repair.Id.ToString(), $"Removed the personal details of repair {repair.Number}"));
        }

        return forgotten;
    }

    /// <summary>All repairs of somebody who wants to be forgotten (rule 10.10).</summary>
    public async Task<Result> ForgetAllAsync(Customer customer, CancellationToken ct)
    {
        foreach (var id in await db.Query<Repair>().Where(r => (r.CustomerId == customer.Id || r.PhoneKey == customer.PhoneKey) && r.RemovedAt == null).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(ct))
        {
            var forgotten = Forget((await repairs.LockAsync(id, ct))!);
            if (!forgotten.IsSuccess)
            {
                return forgotten;
            }
        }

        return Result.Success;
    }
}
