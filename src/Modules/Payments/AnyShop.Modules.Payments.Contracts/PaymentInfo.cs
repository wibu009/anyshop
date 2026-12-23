using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

/// <param name="Reference">What the bank wrote next to a transfer.</param>
/// <param name="CashReceived">What the customer handed over, if it was entered.</param>
public sealed record PaymentInfo(
    Guid Id, Guid OrderId, string Method, decimal Amount, decimal? CashReceived, string? Reference, DateTimeOffset CreatedAt, Actor Actor);
