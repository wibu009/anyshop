using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrders;

public sealed record OrderSummaryResponse(
    Guid Id, string Number, string Channel, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt, ActorResponse Actor);
