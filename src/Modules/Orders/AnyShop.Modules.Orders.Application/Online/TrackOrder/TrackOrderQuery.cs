using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.TrackOrder;

/// <param name="Token">The secret from the customer's link.</param>
[Public]
public sealed record TrackOrderQuery(string? Token) : IQuery<TrackedOrderResponse>;

/// <summary>What a customer may see. No costs, no staff, and personal details only in part.</summary>
/// <param name="AmountDue">What the customer still has to pay.</param>
/// <param name="Arrives">Empty as soon as the goods are there, and while the order waits for money.</param>
/// <param name="IsLate">The goods should have arrived already.</param>
/// <param name="Transfer">Where to send the money, while the order waits for it.</param>
public sealed record TrackedOrderResponse(
    string Number, string Stage, string Delivery, string Payment, string Currency, decimal GoodsTotal, decimal DeliveryFee, decimal Total,
    decimal AmountPaid, decimal AmountRefunded, decimal AmountDue, DateTimeOffset CreatedAt, DateTimeOffset? PayBefore, DateTimeOffset? ReturnableUntil,
    string? CancelReason, bool CanCancel, string ContactName, string ContactPhone, TransferInstructions? Transfer, TrackedShipment? Shipment,
    IReadOnlyList<TrackedLine> Lines, OnlinePaymentState? Online, ExpectedDays? Arrives, bool IsLate, IReadOnlyList<JourneyStep> Journey, PickupPlace? PickupAt);

/// <summary>Only while the customer can still pay online.</summary>
/// <param name="Gateway">Null if the shop turned it off in the meantime.</param>
/// <param name="IsBeingChecked">A try has no result yet.</param>
/// <param name="Problem">Why the last try did not work.</param>
public sealed record OnlinePaymentState(string? Gateway, bool IsBeingChecked, string? Problem);

public sealed record TrackedLine(string ProductName, string Options, string? Serial, decimal Quantity, decimal UnitPrice, decimal LineTotal, string? Note, UnitOfMeasure Unit);

public sealed record TrackedShipment(string Carrier, string? TrackingCode, DateTimeOffset SentAt);

/// <param name="Message">What the customer has to write, so the shop recognizes the payment.</param>
/// <param name="QrText">The content of a VietQR code. Empty if the bank or the currency does not support it.</param>
public sealed record TransferInstructions(string BankName, string AccountNumber, string Holder, decimal Amount, string Message, string? QrText);
