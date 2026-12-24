namespace AnyShop.Modules.Payments.Contracts;

/// <summary>What the customer sent to the bank account of the shop while standing at the counter.</summary>
/// <param name="Reference">The message of the transfer, so somebody can find it in the statement of the bank.</param>
public sealed record SaleTransfer(decimal Amount, string? Reference);
