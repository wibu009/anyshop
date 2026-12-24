using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Offline;

namespace AnyShop.Modules.Orders.Application.Offline.RequestTill;

internal sealed class RequestTillCommandHandler(IOfflineRepository offline, IInventory inventory, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<RequestTillCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RequestTillCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var name = checks.Text(command.Name, "name", "The name of the till", 50);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await offline.FindTillAsync(command.Id, ct) is { } existing)
        {
            return existing.Id;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        offline.Add(OfflineTill.Request(command.Id, await offline.NextTillNumberAsync(ct), name, command.LocationId, actor.Get(), clock.GetUtcNow()));
        return command.Id;
    }
}
