using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Domain.GiftCards;

namespace AnyShop.Modules.Payments.Application.GiftCards;

/// <summary>Sells a card with money on it. It is no sale: the shop owes the money until somebody spends it (rule 6.10).</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
/// <param name="Code">Also chosen by the client, at random. The shop keeps only its hash.</param>
/// <param name="Transfer">The part that the customer sent to the bank account. The rest is cash.</param>
[Requires(Permission.Sell)]
public sealed record SellGiftCardCommand(Guid Id, Guid LocationId, string? Code, decimal? Amount, decimal? Transfer = null, string? Reference = null, Guid? CashShiftId = null)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"gift-card:{Id}";
}

internal sealed class SellGiftCardCommandHandler(
    IGiftCardRepository cards, ShiftFinder shifts, IDrawers drawers, IInventory inventory, ISettings settings, Currency currency, ICurrentAccess access, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<SellGiftCardCommand, SaveOutcome>
{
    /// <summary>The same as for a sale: a person has seen the money on the bank account (rule 6.3).</summary>
    private static readonly RequiresAttribute MayTakeTransfers = new(Permission.TakeTransfers, Permission.ConfirmPayments);

    public async Task<Result<SaveOutcome>> HandleAsync(SellGiftCardCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var code = GiftCardCode.Read(command.Code);
        checks.That(code is not null, "code", "This is not the code of a gift card.");
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount is null or > 0, "amount", "Enter how much is on the card.");
        checks.That(command.Transfer is null || (currency.Round(command.Transfer.Value) == command.Transfer && command.Transfer > 0 && command.Transfer <= command.Amount), "transfer", "The transfer is a part of the amount.");
        checks.OptionalText(command.Reference, "transfer", "The message", 50);
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new { command.LocationId, code!.Hash, command.Amount, command.Transfer });
        if (await cards.FindAsync(command.Id, ct) is { } sold)
        {
            return RequestFingerprint.Compare(sold.Fingerprint, fingerprint);
        }

        if (!await settings.GetAsync(ShopFormat.UsesGiftCards, ct))
        {
            return GiftCardErrors.Off;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (command.Transfer is not null && MayTakeTransfers.Check(access.Get()) is not null)
        {
            return Error.Forbidden("Your role may not take bank transfers. Take cash, or ask somebody who may.");
        }

        if (await cards.FindByCodeAsync(code.Hash, ct) is not null)
        {
            return GiftCardErrors.CodeTaken;
        }

        var card = GiftCard.Create(command.Id, code, command.LocationId, fingerprint, actor.Get(), clock.GetUtcNow());
        cards.Add(card);
        var cash = command.Amount!.Value - (command.Transfer ?? 0);
        Guid? shiftId = null;
        if (cash > 0)
        {
            var shift = await shifts.LockAsync(command.LocationId, command.CashShiftId, ct);
            if (!shift.IsSuccess)
            {
                return shift.Error;
            }

            shiftId = shift.Value.Id;
            var moved = await drawers.MoveAsync(card.Id, shift.Value.Id, cash, $"Gift card …{card.LastFour}", ct);
            if (!moved.IsSuccess)
            {
                return moved.Error;
            }
        }
        else
        {
            // As for a sale: it works without a drawer, but whoever closes one can compare it with the bank (rule 6.3).
            var shift = await shifts.KeepOpenAsync(command.LocationId, command.CashShiftId, ct);
            shiftId = shift.IsSuccess ? shift.Value.Id : null;
        }

        cards.Add(GiftCardMove.Sold(card, command.Amount.Value, cash, shiftId, string.IsNullOrWhiteSpace(command.Reference) ? null : command.Reference.Trim()));
        return SaveOutcome.Created;
    }
}
