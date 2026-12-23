namespace AnyShop.Modules.Payments.Contracts;

/// <summary>How a counter sale is paid. The parts add up to the total of the order.</summary>
/// <param name="CashShiftId">Can be empty if only one shift is open at the location.</param>
/// <param name="Cash">What stays in the drawer.</param>
/// <param name="ExchangeCredit">What the customer pays with goods they brought back (rule 7.4).</param>
/// <param name="CashReceived">What the customer handed over, before change. Only for the receipt.</param>
public sealed record SalePayment(
    Guid OrderId, Guid LocationId, Guid? CashShiftId, decimal Cash, decimal ExchangeCredit = 0, decimal? CashReceived = null);
