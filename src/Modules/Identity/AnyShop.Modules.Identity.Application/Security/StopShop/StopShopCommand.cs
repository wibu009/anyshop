using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Security.StopShop;

/// <summary>
/// For the moment when the owner thinks that somebody broke in. Everybody else is signed out, no AI gets in, and what a thief would want
/// to do waits. It asks for no confirmation, because it only takes something away and every minute counts.
/// </summary>
[OwnerOnly]
public sealed record StopShopCommand : ICommand<DateTimeOffset>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}

[OwnerOnly]
[Confirmed]
public sealed record ResumeShopCommand : ICommand<bool>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
