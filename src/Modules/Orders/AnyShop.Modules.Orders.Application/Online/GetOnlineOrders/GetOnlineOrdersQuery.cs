using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;

/// <param name="OpenOnly">Only orders that still need work.</param>
/// <param name="Before">The last order of the previous page.</param>
[Requires(Permission.ManageOnlineOrders, Permission.ConfirmPayments, Permission.ApproveRefunds)]
public sealed record GetOnlineOrdersQuery(bool OpenOnly, Guid? Before) : IQuery<IReadOnlyList<OnlineOrderSummary>>;

/// <param name="Owed">What the shop still has to pay back.</param>
/// <param name="OnItsWayBack">The part of it that a payment gateway was asked to pay back.</param>
/// <param name="Shipment">The status of the last shipment.</param>
/// <param name="MissesGoods">The goods it holds are gone, for example sold without a connection (rule 8.2). Somebody has to decide.</param>
/// <param name="IsMoneyHeld">The customer paid, but the payment gateway keeps the money back. Somebody has to look into its portal.</param>
/// <param name="IsLate">The goods should be with the customer already.</param>
/// <param name="IsReady">Packed, and the customer picks it up.</param>
/// <param name="IsWaitingForMoney">Nobody has to prepare it before all of the money is there.</param>
/// <param name="HasCarrierProblem">Something went wrong at the carrier that people have to decide.</param>
/// <param name="IsBooked">A carrier comes for the goods.</param>
/// <param name="IsBackFromCarrier">The carrier says that it brought the goods back. Somebody has to look at them.</param>
/// <param name="Source">Where it came from.</param>
/// <param name="WaitsFor">The customer ordered before the goods were there. They should come on this day.</param>
/// <param name="IsRefundWaiting">Someone asked for a refund, and it is not approved yet.</param>
public sealed record OnlineOrderSummary(
    Guid Id, string Number, string Status, string PaymentStatus, string FulfillmentStatus, bool IsOnTheWay, string Delivery, string Payment,
    string Customer, string Phone, string Currency, decimal Total, DateTimeOffset CreatedAt, DateTimeOffset? PayBefore, bool IsRefundWaiting,
    DateTimeOffset? ConfirmBefore, decimal Owed, string? Shipment, decimal OnItsWayBack,
    bool IsMoneyHeld, bool MissesGoods, bool IsLate, DateOnly? ArriveUntil, bool IsReady,
    bool IsWaitingForMoney, bool IsBooked, bool IsBackFromCarrier, bool HasCarrierProblem, string Source, DateOnly? WaitsFor);
