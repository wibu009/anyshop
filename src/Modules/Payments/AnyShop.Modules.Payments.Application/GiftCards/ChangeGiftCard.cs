using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.GiftCards;

/// <summary>Gives a lost card a new code. The old one does nothing any more. Whoever does it could spend the money, so not everybody may.</summary>
/// <param name="Code">Chosen by the client, as for a new card.</param>
[Requires(Permission.ConfirmPayments)]
[PausedInEmergency]
public sealed record ReplaceGiftCardCommand(Guid Id, string? Code, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"gift-card:{Id}";
}

internal sealed class ReplaceGiftCardCommandHandler(IGiftCardRepository cards, IAuditLog audit, ICurrentActor actor) : ICommandHandler<ReplaceGiftCardCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReplaceGiftCardCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var code = GiftCardCode.Read(command.Code);
        checks.That(code is not null, "code", "This is not the code of a gift card.");
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!actor.Get().IsHuman)
        {
            return GiftCardErrors.PeopleOnly;
        }

        await cards.LockAsync([command.Id], ct);
        if (await cards.FindAsync(command.Id, ct) is not { } card)
        {
            return GiftCardErrors.Unknown;
        }

        if (card.CodeHash == code!.Hash)
        {
            // Sent again after a lost answer.
            return card.Id;
        }

        if (await cards.FindByCodeAsync(code.Hash, ct) is not null)
        {
            return GiftCardErrors.CodeTaken;
        }

        audit.Record(new AuditEvent("gift_card.replaced", "GiftCard", card.Id.ToString(), $"Replaced the gift card …{card.LastFour} with …{code.LastFour}: {reason}"));
        card.Replace(code);
        return card.Id;
    }
}

/// <summary>Pays everything that is left on a card back in cash, for example because it was sold by mistake.</summary>
/// <param name="PayoutId">Chosen by the client, so it can repeat the command safely.</param>
/// <param name="ExpectedAmount">What the page showed.</param>
[Requires(Permission.ConfirmPayments)]
[PausedInEmergency]
public sealed record PayOutGiftCardCommand(Guid Id, Guid PayoutId, Guid LocationId, Guid? CashShiftId, decimal? ExpectedAmount, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"gift-card:{Id}";
}

internal sealed class PayOutGiftCardCommandHandler(
    IGiftCardRepository cards, ShiftFinder shifts, IDrawers drawers, IInventory inventory, DailyRefunds daily, IReadDb db, IAuditLog audit, Currency currency, ICurrentAccess access, ICurrentActor actor, TimeProvider clock)
    : ICommandHandler<PayOutGiftCardCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(PayOutGiftCardCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.ExpectedAmount is >= 0, "expectedAmount", "The amount that the page shows is required.");
        checks.That(command.PayoutId != Guid.Empty, "payoutId", "The payment needs its own ID.");
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!actor.Get().IsHuman)
        {
            return GiftCardErrors.PeopleOnly;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (await cards.FindAsync(command.Id, ct) is not { } card)
        {
            return GiftCardErrors.Unknown;
        }

        // Sent again after a lost answer. The drawer may be closed by now. Two of them take turns before this.
        if (await db.Query<GiftCardMove>().AnyAsync(m => m.Id == command.PayoutId && m.GiftCardId == command.Id, ct))
        {
            return card.Id;
        }

        // The drawer, the limit and then the card, as every refund does, so nobody waits in a circle.
        var shift = await shifts.LockAsync(command.LocationId, command.CashShiftId, ct);
        if (!shift.IsSuccess)
        {
            return shift.Error;
        }

        var withinLimit = await daily.CheckAsync(command.ExpectedAmount!.Value, ct);
        if (!withinLimit.IsSuccess)
        {
            return withinLimit.Error;
        }

        await cards.LockAsync([command.Id], ct);
        var left = await cards.GetBalanceAsync(card.Id, ct);
        if (left <= 0)
        {
            return GiftCardErrors.Empty;
        }

        if (left != command.ExpectedAmount)
        {
            return GiftCardErrors.NotEnough(card.LastFour, left);
        }

        if (left > access.Get().MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.Get().MaxRefund!.Value);
        }

        var moved = await drawers.MoveAsync(command.PayoutId, shift.Value.Id, -left, $"Gift card …{card.LastFour}", ct);
        if (!moved.IsSuccess)
        {
            return moved.Error;
        }

        cards.Add(GiftCardMove.PaidOut(command.PayoutId, card.Id, left, shift.Value.Id, actor.Get(), clock.GetUtcNow()));
        audit.Record(new AuditEvent("gift_card.paid_out", "GiftCard", card.Id.ToString(), $"Paid {DecimalText.Format(left)} {currency.Code} of the gift card …{card.LastFour} back in cash: {reason}"));
        return card.Id;
    }
}
