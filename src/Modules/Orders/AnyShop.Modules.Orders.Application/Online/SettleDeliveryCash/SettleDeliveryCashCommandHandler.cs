using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.SettleDeliveryCash;

internal sealed class SettleDeliveryCashCommandHandler(OwedCash owed, IDeliveryCash cash, Currency currency)
    : ICommandHandler<SettleDeliveryCashCommand, Guid>
{
    private static readonly Error NotOwed = Error.Conflict(
        "already_settled", "One of these payments was already paid out, or belongs to another location. Load the page again.");

    public async Task<Result<Guid>> HandleAsync(SettleDeliveryCashCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var ids = (command.PaymentIds ?? []).Distinct().ToList();
        checks.That(ids.Count is > 0 and <= 500, "paymentIds", "Choose 1 to 500 payments.");
        currency.CheckUnitAmount(checks, command.Received, "received", "The amount");
        var note = checks.OptionalText(command.Note, "note", "The note", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await cash.IsSavedAsync(command.Id, ct) && ids.Except((await owed.GetAsync(ct)).Select(p => p.PaymentId)).Any())
        {
            return NotOwed;
        }

        var settled = await cash.SettleAsync(command.Id, ids, command.Received!.Value, note, ct, command.CashShiftId);
        return settled.IsSuccess ? command.Id : settled.Error;
    }
}
