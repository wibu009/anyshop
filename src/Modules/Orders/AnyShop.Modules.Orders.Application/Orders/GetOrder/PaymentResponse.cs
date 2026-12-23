using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record PaymentResponse(Guid Id, string Method, decimal Amount, DateTimeOffset CreatedAt, ActorResponse Actor);
