using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

/// <param name="CashReceived">What the customer handed over, if it was entered.</param>
public sealed record PaymentInfo(Guid Id, string Method, decimal Amount, decimal? CashReceived, DateTimeOffset CreatedAt, Actor Actor);
