using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales;

/// <summary>The part of a payment at the counter that the customer sent to the bank account. The rest is cash.</summary>
/// <param name="Reference">The message in the code that the customer scanned.</param>
public sealed record TransferPart(decimal? Amount, string? Reference = null)
{
    internal static void Check(InputChecks checks, TransferPart? part, Currency currency)
    {
        if (part is null)
        {
            return;
        }

        currency.CheckUnitAmount(checks, part.Amount, "transfer", "The transfer");
        checks.That(part.Amount is null or > 0, "transfer", "Enter the amount that arrived.");
        checks.OptionalText(part.Reference, "transfer", "The message", 50);
    }

    internal SaleTransfer ToPayment() => new(Amount!.Value, string.IsNullOrWhiteSpace(Reference) ? null : Reference.Trim());
}

/// <summary>The part that a gift card pays (rule 6.10).</summary>
public sealed record CardPart(string? Code, decimal? Amount)
{
    private const int Most = 10;

    internal static void Check(InputChecks checks, List<CardPart>? cards, Currency currency)
    {
        if (cards is null)
        {
            return;
        }

        checks.That(cards.Count <= Most && cards.All(c => c is { Code.Length: > 0 and <= 40, Amount: > 0 } && currency.Round(c.Amount.Value) == c.Amount), "giftCards", "Every gift card needs its code and an amount.");
        checks.That(cards.Select(c => GiftCardPart.Clean(c?.Code)).Distinct().Count() == cards.Count, "giftCards", "A gift card appears twice.");
    }
}

/// <summary>Takes the money at the counter, in the same way for a sale, an exchange and an online order that the customer picks up.</summary>
internal sealed class CounterPayments(IPayments payments, ICurrentAccess access)
{
    /// <summary>A person sees on the bank account that the money arrived (rule 6.3), so not everybody may say so.</summary>
    public static readonly RequiresAttribute MayTakeTransfers = new(Permission.TakeTransfers, Permission.ConfirmPayments);

    private static readonly Error NoTransfers = Error.Forbidden("Your role may not take bank transfers. Take cash, or ask somebody who may.");

    /// <param name="due">What the customer pays now. What is not transferred is cash.</param>
    /// <param name="giftCards">What gift cards pay of it.</param>
    /// <param name="credit">What returned goods pay.</param>
    /// <param name="locationId">Where the money comes in, if it is not where the goods were sold.</param>
    public async Task<Result<OrderBalance>> TakeAsync(
        Order order, decimal due, TransferPart? transfer, Guid? cashShiftId, decimal? cashReceived, CancellationToken ct, decimal credit = 0, Guid? locationId = null,
        IReadOnlyList<CardPart>? giftCards = null)
    {
        if (transfer is not null && MayTakeTransfers.Check(access.Get()) is not null)
        {
            return NoTransfers;
        }

        var cards = giftCards?.Select(c => new GiftCardPart(c.Code!, c.Amount!.Value)).ToList();
        if (cards?.Sum(c => c.Amount) is { } byCard)
        {
            if (byCard > due)
            {
                return Error.InvalidField("giftCards", $"The customer has to pay {DecimalText.Format(due)}, so the gift cards cannot pay more.");
            }

            due -= byCard;
        }

        var part = transfer?.ToPayment();
        return part?.Amount > due
            ? Error.InvalidField("transfer", $"The customer has to pay {DecimalText.Format(due)}, so the transfer cannot be more.")
            : await payments.RecordSaleAsync(
                new SalePayment(order.Id, locationId ?? order.LocationId, cashShiftId, due - (part?.Amount ?? 0), credit, cashReceived, part, cards), ct);
    }
}
