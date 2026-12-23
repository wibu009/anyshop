using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Security.ChangeRefundLimit;

/// <param name="Limit">Empty for no limit.</param>
[OwnerOnly]
[Confirmed(PasskeyOnly = true)]
public sealed record ChangeRefundLimitCommand(decimal? Limit) : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
