using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;

/// <summary>What carriers collected and still owe the shop (rule 6.8).</summary>
[Requires(Permission.ConfirmPayments)]
public sealed record GetDeliveryCashQuery : IQuery<IReadOnlyList<OwedDeliveryCash>>;

/// <param name="LocationId">Where the order belongs, so the cash goes into a drawer there.</param>
/// <param name="Courier">Who of the shop has the cash, if no carrier does.</param>
/// <param name="PaidOutAt">When the carrier paid it out, as it says itself. Nobody has checked that in the shop yet.</param>
/// <param name="CarrierFee">What the carrier charges for this parcel, and may have kept back.</param>
public sealed record OwedDeliveryCash(
    Guid PaymentId, Guid OrderId, string Number, string Carrier, string? TrackingCode, string Currency, decimal Amount, DateTimeOffset CollectedAt, Guid LocationId, ActorResponse? Courier,
    DateTimeOffset? PaidOutAt, decimal? CarrierFee);
