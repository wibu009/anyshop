using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <param name="ExchangedFor">The order with the goods that the customer took instead.</param>
public sealed record ReturnResponse(
    Guid Id, Guid LocationId, decimal Amount, OrderLink? ExchangedFor, DateTimeOffset CreatedAt, ActorResponse Actor,
    IReadOnlyList<ReturnLineResponse> Lines);
