using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Sessions.EndSession;

/// <summary>Signs the own account out on one device. Not confirmed again, because it has to be quick.</summary>
[SignedIn]
public sealed record EndSessionCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
