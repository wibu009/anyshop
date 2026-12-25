using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Locations.ChangeLocation;

/// <summary>Adds a location, or changes its name, address and place on the map. Safe to repeat.</summary>
/// <param name="Id">Chosen by the client.</param>
[Requires(Permission.PublishConfiguration)]
[PausedInEmergency]
public sealed record SaveLocationCommand(Guid Id, string? Name, string? Address, double? Latitude, double? Longitude, bool IsNew) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"location:{Id}";
}

/// <summary>Nothing new happens there any more. Refused while something is open. It can be opened again.</summary>
[Requires(Permission.PublishConfiguration)]
[PausedInEmergency]
public sealed record CloseLocationCommand(Guid Id, bool IsClosed) : ICommand<Guid>, ITransactionalCommand
{
    // The same as for choosing the location of the web shop, because the web shop must never sell from a closed one.
    string ITransactionalCommand.LockKey => "online-location";
}
