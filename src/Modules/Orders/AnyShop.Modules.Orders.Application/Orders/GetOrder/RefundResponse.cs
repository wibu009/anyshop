using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record RefundResponse(
    Guid Id, Guid? ReturnId, string Method, decimal Amount, DateTimeOffset CreatedAt, ActorResponse Actor);
