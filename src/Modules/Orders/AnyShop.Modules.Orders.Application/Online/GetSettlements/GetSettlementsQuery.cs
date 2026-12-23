using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.GetSettlements;

/// <summary>What carriers paid out, with the difference to what they collected.</summary>
[Requires(Permission.ConfirmPayments)]
public sealed record GetSettlementsQuery : IQuery<IReadOnlyList<SettlementResponse>>;

public sealed record SettlementResponse(
    Guid Id, int Payments, decimal Expected, decimal Received, string? Note, DateTimeOffset CreatedAt, ActorResponse Actor);
