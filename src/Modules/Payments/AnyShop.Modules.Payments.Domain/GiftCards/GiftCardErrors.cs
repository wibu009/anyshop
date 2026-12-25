using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain.GiftCards;

public static class GiftCardErrors
{
    public static readonly Error NotFound = Error.NotFound("No gift card has this code. Look at it again: it has 16 letters and digits.");

    public static readonly Error Unknown = Error.NotFound("This gift card does not exist.");

    public static readonly Error Off = Error.Conflict("gift_cards_off", "This shop does not sell gift cards. The owner can turn them on in the shop settings.");

    public static readonly Error PeopleOnly = Error.Forbidden("Only a person can do this, not an AI.");

    public static readonly Error CodeTaken = Error.Conflict("code_taken", "This code belongs to another card already. Make a new one.");

    public static readonly Error Empty = Error.Conflict("gift_card_empty", "There is no money left on this card.");

    public static Error NotEnough(string lastFour, decimal left) => Error.Conflict("gift_card_too_small",
        $"The card that ends in {lastFour} has only {DecimalText.Format(left)} left.");
}
