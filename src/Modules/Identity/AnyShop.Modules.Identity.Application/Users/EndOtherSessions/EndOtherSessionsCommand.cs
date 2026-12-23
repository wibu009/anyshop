using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Users.EndOtherSessions;

/// <summary>Signs the account out everywhere else, for example after losing a computer.</summary>
[SignedIn]
public sealed record EndOtherSessionsCommand : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
