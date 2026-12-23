using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

public sealed record RefundRequestInfo(
    Guid Id, Guid OrderId, decimal Amount, string Destination, string Status, DateTimeOffset RequestedAt, Actor RequestedBy, DateTimeOffset? DecidedAt,
    Actor? DecidedBy);
