using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;

namespace AnyShop.Modules.Orders.Application.Offline.DecideTill;

internal sealed class AllowTillCommandHandler(IOfflineRepository offline, IInventory inventory, IAuditLog audit, TimeProvider clock) : ICommandHandler<AllowTillCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AllowTillCommand command, CancellationToken ct)
    {
        if (await offline.FindTillAsync(command.Id, ct) is not { } till)
        {
            return OfflineErrors.TillNotFound;
        }

        var location = await inventory.CheckLocationAsync(till.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var allowed = till.Allow(clock.GetUtcNow());
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        audit.Record(new AuditEvent("till.allowed", "Till", till.Number.ToString(), $"Let the till \"{till.Name}\" sell without a connection"));
        return till.Id;
    }
}

internal sealed class BlockTillCommandHandler(IOfflineRepository offline, IAuditLog audit, TimeProvider clock) : ICommandHandler<BlockTillCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(BlockTillCommand command, CancellationToken ct)
    {
        if (await offline.FindTillAsync(command.Id, ct) is not { } till)
        {
            return OfflineErrors.TillNotFound;
        }

        till.Block(clock.GetUtcNow());
        audit.Record(new AuditEvent("till.blocked", "Till", till.Number.ToString(), $"Blocked the till \"{till.Name}\""));
        return till.Id;
    }
}
