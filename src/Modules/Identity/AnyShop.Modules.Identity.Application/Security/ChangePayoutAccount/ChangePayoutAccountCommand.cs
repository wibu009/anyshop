using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Security.ChangePayoutAccount;

/// <summary>The bank account that customers pay to. Without a bank name, the shop stops taking bank transfers.</summary>
[OwnerOnly]
[Confirmed(PasskeyOnly = true)]
[PausedInEmergency]
public sealed record ChangePayoutAccountCommand(string? BankName, string? BankCode, string? AccountNumber, string? Holder)
    : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
