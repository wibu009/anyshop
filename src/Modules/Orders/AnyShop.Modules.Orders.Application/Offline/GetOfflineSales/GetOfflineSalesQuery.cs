using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Offline.GetOfflineSales;

/// <param name="OpenOnly">Only sales that somebody has to look at.</param>
[Requires(Permission.ReviewOfflineSales)]
public sealed record GetOfflineSalesQuery(bool OpenOnly) : IQuery<IReadOnlyList<OfflineSaleResponse>>;

/// <param name="IsInTheBooks">There is an order with the same ID.</param>
/// <param name="SoldBy">As the till says. The server cannot check it.</param>
public sealed record OfflineSaleResponse(
    Guid Id, string Number, string Till, string Status, bool IsInTheBooks, bool NeedsReview, decimal Total, DateTimeOffset SoldAt, ActorResponse SoldBy,
    DateTimeOffset ReceivedAt, IReadOnlyList<string> Problems, IReadOnlyList<OfflineSaleLineResponse> Lines, DateTimeOffset? ReviewedAt,
    ActorResponse? ReviewedBy, string? ReviewNote);

public sealed record OfflineSaleLineResponse(string Name, string? Serial, decimal Quantity, decimal UnitPrice);
