using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security.ChangeRefundLimit;

internal sealed class ChangeRefundLimitCommandHandler(ISecurityRepository security, SensitiveChanges changes, Currency currency)
    : ICommandHandler<ChangeRefundLimitCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(ChangeRefundLimitCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        if (command.Limit is not null)
        {
            currency.CheckUnitAmount(checks, command.Limit, "limit", "The limit");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var current = (await security.GetAsync(ct)).DailyRefundLimit;
        if (current == command.Limit)
        {
            return ChangeOutcome.Applied;
        }

        return await changes.RequestAsync(ChangeKind.DailyRefundLimit,
            $"Change the limit for cash refunds in 24 hours from {Show(current)} to {Show(command.Limit)}",
            new NewDailyRefundLimit(command.Limit), ct, isStricter: command.Limit is not null && (current is null || command.Limit < current));

        string Show(decimal? limit) => limit is null ? "no limit" : $"{DecimalText.Format(limit.Value)} {currency.Code}";
    }
}
