namespace AnyShop.Modules.Payments.Contracts;

/// <summary>How much money came in and went out for an order.</summary>
public sealed record OrderBalance(decimal Paid, decimal Refunded);
