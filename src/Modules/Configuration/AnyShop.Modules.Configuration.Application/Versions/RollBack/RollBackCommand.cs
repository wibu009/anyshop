using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Versions.RollBack;

/// <param name="ToVersion">The version to publish again.</param>
/// <param name="CurrentVersion">The version the person saw as published.</param>
[Requires(Permission.PublishConfiguration)]
[PausedInEmergency(ExceptOwner = true)]
public sealed record RollBackCommand(int ToVersion, int CurrentVersion) : ICommand<int>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => ConfigurationLock.Key;
}
