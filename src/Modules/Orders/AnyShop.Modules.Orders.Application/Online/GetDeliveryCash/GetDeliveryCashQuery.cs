using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;

/// <summary>What carriers collected and still owe the shop (rule 6.8).</summary>
[Requires(Permission.ConfirmPayments)]
public sealed record GetDeliveryCashQuery : IQuery<IReadOnlyList<OwedDeliveryCash>>;

public sealed record OwedDeliveryCash(
    Guid PaymentId, Guid OrderId, string Number, string Carrier, string? TrackingCode, string Currency, decimal Amount, DateTimeOffset CollectedAt);
