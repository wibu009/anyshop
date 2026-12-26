using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <summary>The part of an order that a counter sale does not have.</summary>
/// <param name="Source">Where it came from. Everything but "Web" was written down by the staff.</param>
/// <param name="IsLate">The goods should be with the customer already.</param>
/// <param name="WaitsFor">Some of the goods should come into the shop on this day.</param>
/// <param name="MissesGoods">They are not there yet, or belong to orders that came earlier.</param>
/// <param name="DueNow">The part of it that comes before the goods, such as a deposit.</param>
/// <param name="Due">What the customer still has to pay.</param>
public sealed record OnlineOrderResponse(
    string Delivery, string Payment, decimal DeliveryFee, DateTimeOffset? PayBefore, DateTimeOffset? ConfirmBefore, bool IsOnTheWay, decimal Due,
    DateTimeOffset? CancelledAt, string? CancelReason, ContactResponse Contact, IReadOnlyList<ShipmentResponse> Shipments,
    IReadOnlyList<GatewayPaymentInfo> GatewayPayments, IReadOnlyList<GatewayRefundResponse> GatewayRefunds,
    ExpectedDays? Arrives, bool IsLate, IReadOnlyList<JourneyStep> Journey, IReadOnlyList<BookingResponse> Bookings, bool IsBooked, string Source, IReadOnlyList<MessageResponse> Messages, decimal Deposit, bool IsDepositPaid, DateOnly? WaitsFor, bool MissesGoods, decimal DueNow, FollowedOrder? Marketplace);

/// <summary>An order that a marketplace follows. People do nothing with it here.</summary>
/// <param name="Number">What the marketplace calls it.</param>
/// <param name="IsFollowed">False after the marketplace was disconnected, or when everything is done.</param>
public sealed record FollowedOrder(string Name, string Number, bool IsFollowed, string? Problem);

/// <summary>What the shop told the customer by email.</summary>
public sealed record MessageResponse(Guid Id, string News, string Status, string? Problem, DateTimeOffset CreatedAt, DateTimeOffset? ClosedAt);

/// <summary>What the shop agreed with a connected carrier.</summary>
/// <param name="Problem">What went wrong, or the words of the carrier.</param>
/// <param name="NeedsLook">Somebody has to look at it.</param>
public sealed record BookingResponse(
    Guid Id, string Carrier, bool IsTest, string Status, string Stage, string? TrackingCode, decimal ToCollect, decimal? Fee, string? Problem, bool NeedsLook, Guid? ShipmentId,
    DateTimeOffset? PaidOutAt, DateTimeOffset CreatedAt, ActorResponse Actor);

/// <param name="NeedsPerson">The gateway gives no clear answer, so somebody has to look into its portal.</param>
public sealed record GatewayRefundResponse(
    Guid Id, Guid PaymentId, decimal Amount, string Status, bool NeedsPerson, string? Detail, DateTimeOffset RequestedAt, ActorResponse RequestedBy);

/// <param name="IsMasked">The role of the reader does not allow full contact details.</param>
public sealed record ContactResponse(
    string Name, string Phone, string? Email, string? Address, string? Note, bool IsMasked, bool IsRemoved);

public sealed record ShipmentResponse(
    Guid Id, string Carrier, string? TrackingCode, decimal ToCollect, string Status, string? FailureReason, DateTimeOffset SentAt, DateTimeOffset? ClosedAt, ActorResponse Actor, ActorResponse? Courier);

public sealed record RefundRequestResponse(
    Guid Id, decimal Amount, string? Destination, string Status, DateTimeOffset RequestedAt, ActorResponse RequestedBy, DateTimeOffset? DecidedAt,
    ActorResponse? DecidedBy);
