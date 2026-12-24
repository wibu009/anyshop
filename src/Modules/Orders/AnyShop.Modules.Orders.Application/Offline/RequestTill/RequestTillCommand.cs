using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Offline.RequestTill;

/// <summary>Asks the owner to let this browser sell without a connection. Safe to repeat.</summary>
/// <param name="Id">Chosen by the browser, which keeps it.</param>
[Requires(Permission.Sell)]
public sealed record RequestTillCommand(Guid Id, Guid LocationId, string? Name) : ICommand<Guid>, ITransactionalCommand
{
    // One after another, because each gets the next number.
    string ITransactionalCommand.LockKey => "offline-tills";
}
