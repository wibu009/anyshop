using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record ReturnResponse(
    Guid Id, Guid LocationId, DateTimeOffset CreatedAt, ActorResponse Actor, IReadOnlyList<ReturnLineResponse> Lines);
