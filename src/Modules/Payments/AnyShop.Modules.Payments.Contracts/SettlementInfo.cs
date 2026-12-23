using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

/// <param name="Expected">What the customers paid to the carrier.</param>
/// <param name="Received">What the carrier paid to the shop.</param>
public sealed record SettlementInfo(
    Guid Id, decimal Expected, decimal Received, string? Note, DateTimeOffset CreatedAt, Actor Actor, IReadOnlyList<Guid> OrderIds);
