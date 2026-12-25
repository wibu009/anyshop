using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrders;

/// <param name="Source">Where an online order came from.</param>
public sealed record OrderSummaryResponse(
    Guid Id, string Number, string Channel, string? Source, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt, ActorResponse Actor);
