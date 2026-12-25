using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Offline.DecideTill;

/// <summary>What an allowed till sends goes into the books without a price check, so it needs a fresh confirmation.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record AllowTillCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "offline-tills";
}

/// <summary>Only takes something away, so it works at once.</summary>
[OwnerOnly]
public sealed record BlockTillCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "offline-tills";
}
