using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <param name="Reference">What the bank wrote next to a transfer.</param>
/// <param name="CashReceived">What the customer handed over, if it was entered.</param>
public sealed record PaymentResponse(
    Guid Id, string Method, decimal Amount, decimal? CashReceived, decimal? Change, string? Reference, DateTimeOffset CreatedAt, ActorResponse Actor);
