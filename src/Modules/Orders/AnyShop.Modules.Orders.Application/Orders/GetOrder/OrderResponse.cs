using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record OrderResponse(
    Guid Id, string Number, string Channel, Guid LocationId, string Status, string PaymentStatus, string FulfillmentStatus,
    string Currency, decimal Total, DateTimeOffset CreatedAt, ActorResponse Actor,
    IReadOnlyList<OrderLineResponse> Lines, IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<RefundResponse> Refunds, IReadOnlyList<ReturnResponse> Returns);
