namespace AnyShop.Modules.Payments.Contracts;

/// <summary>The money for returned goods.</summary>
/// <param name="Cash">What leaves the drawer.</param>
/// <param name="ExchangeCredit">What pays for the new goods of an exchange (rule 7.4).</param>
public sealed record ReturnRefund(
    Guid OrderId, Guid? ReturnId, Guid LocationId, Guid? CashShiftId, decimal Cash, decimal ExchangeCredit = 0);
