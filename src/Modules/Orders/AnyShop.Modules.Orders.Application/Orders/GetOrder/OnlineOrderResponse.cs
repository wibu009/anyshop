using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <summary>The part of an order that only orders from the web shop have.</summary>
/// <param name="Owed">What the shop owes the customer now.</param>
/// <param name="Due">What the customer still has to pay.</param>
public sealed record OnlineOrderResponse(
    string Delivery, string Payment, decimal DeliveryFee, DateTimeOffset? PayBefore, DateTimeOffset? ConfirmBefore, bool IsOnTheWay, decimal Due, decimal Owed,
    DateTimeOffset? CancelledAt, string? CancelReason, ContactResponse Contact, IReadOnlyList<ShipmentResponse> Shipments,
    IReadOnlyList<RefundRequestResponse> RefundRequests, IReadOnlyList<GatewayPaymentInfo> GatewayPayments, IReadOnlyList<GatewayRefundResponse> GatewayRefunds);

/// <param name="NeedsPerson">The gateway gives no clear answer, so somebody has to look into its portal.</param>
public sealed record GatewayRefundResponse(
    Guid Id, Guid PaymentId, decimal Amount, string Status, bool NeedsPerson, string? Detail, DateTimeOffset RequestedAt, ActorResponse RequestedBy);

/// <param name="IsMasked">The role of the reader does not allow full contact details.</param>
public sealed record ContactResponse(
    string Name, string Phone, string? Email, string? Address, string? Note, bool IsMasked, bool IsRemoved);

public sealed record ShipmentResponse(
    Guid Id, string Carrier, string? TrackingCode, decimal ToCollect, string Status, string? FailureReason, DateTimeOffset SentAt, DateTimeOffset? ClosedAt, ActorResponse Actor);

public sealed record RefundRequestResponse(
    Guid Id, decimal Amount, string? Destination, string Status, DateTimeOffset RequestedAt, ActorResponse RequestedBy, DateTimeOffset? DecidedAt,
    ActorResponse? DecidedBy);
