namespace AnyShop.Modules.Payments.Contracts;

/// <summary>The money for returned goods.</summary>
/// <param name="Cash">What the customer gets. What a gift card paid goes back to the card first, and only the rest leaves the drawer.</param>
/// <param name="OnlyGiftCards">The customer gets the rest later in another way.</param>
/// <param name="ExchangeCredit">What pays for the new goods of an exchange (rule 7.4).</param>
public sealed record ReturnRefund(
    Guid OrderId, Guid? ReturnId, Guid LocationId, Guid? CashShiftId, decimal Cash, decimal ExchangeCredit = 0,
    bool OnlyGiftCards = false);
