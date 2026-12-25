using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Locations.SellOnlineFrom;

/// <summary>Chooses the location whose stock the web shop sells. Orders that exist already stay where they are.</summary>
[Requires(Permission.PublishConfiguration)]
[PausedInEmergency]
public sealed record SellOnlineFromCommand(Guid LocationId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "online-location";
}
