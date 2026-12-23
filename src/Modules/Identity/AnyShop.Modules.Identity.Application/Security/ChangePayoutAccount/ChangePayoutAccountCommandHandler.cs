using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security.ChangePayoutAccount;

internal sealed class ChangePayoutAccountCommandHandler(IPayoutAccount current, SensitiveChanges changes)
    : ICommandHandler<ChangePayoutAccountCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(ChangePayoutAccountCommand command, CancellationToken ct)
    {
        var before = await current.GetAsync(ct);
        PayoutAccount? after = null;
        if (!string.IsNullOrWhiteSpace(command.BankName))
        {
            var checks = new InputChecks();
            var bank = checks.Text(command.BankName, "bankName", "The bank", 100);
            var number = string.Concat(checks.Text(command.AccountNumber, "accountNumber", "The account number", 40).Where(c => !char.IsWhiteSpace(c)));
            checks.That(number.All(char.IsAsciiLetterOrDigit), "accountNumber", "An account number has only letters and digits.");
            var holder = checks.Text(command.Holder, "holder", "The name of the account holder", 100);
            var code = string.IsNullOrWhiteSpace(command.BankCode) ? null : command.BankCode.Trim();
            checks.That(code is null || (code.Length == 6 && code.All(char.IsAsciiDigit)), "bankCode", "The code of a bank has 6 digits.");
            if (checks.Error is { } error)
            {
                return error;
            }

            after = new PayoutAccount(bank, code, number, holder);
        }

        if (before == after)
        {
            return ChangeOutcome.Applied;
        }

        // Taking no transfers at all gives a thief nothing.
        return await changes.RequestAsync(ChangeKind.PayoutAccount,
            $"Change the bank account that customers pay to from {Show(before)} to {Show(after)}", new NewPayoutAccount(after), ct, isStricter: after is null);

        static string Show(PayoutAccount? account) => account is null ? "none" : $"{account.AccountNumber} at {account.BankName} ({account.Holder})";
    }
}
