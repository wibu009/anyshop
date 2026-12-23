using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Security.ChangeNotificationEmail;

[OwnerOnly]
[Confirmed(PasskeyOnly = true)]
public sealed record ChangeNotificationEmailCommand(string? Email) : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
