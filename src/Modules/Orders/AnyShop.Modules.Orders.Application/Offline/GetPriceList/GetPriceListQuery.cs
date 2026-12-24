using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Offline.GetPriceList;

/// <summary>Everything a till needs to sell without a connection. It has no costs and no customers in it.</summary>
[Requires(Permission.Sell)]
public sealed record GetPriceListQuery(Guid TillId) : IQuery<TillState>;

/// <param name="PriceList">Only for a till that the owner has allowed.</param>
public sealed record TillState(string Status, string Name, PriceList? PriceList);

/// <param name="GoodUntil">After that, the till must not sell without a connection (rule 8.5).</param>
/// <param name="MaxDiscountPercent">What the shop and the role of the signed-in person allow.</param>
public sealed record PriceList(
    string Prefix, Guid LocationId, DateTimeOffset At, DateTimeOffset GoodUntil, bool PricesIncludeTax, decimal MaxDiscountPercent, bool DiscountReasonRequired,
    int ReturnDays, string ReceiptHeader, string ReceiptFooter, string ReceiptPaper, IReadOnlyList<PriceListItem> Items, IReadOnlyList<PriceListPiece> Pieces);

public sealed record PriceListItem(
    Guid Id, string ProductName, string Options, string Sku, string? Barcode, decimal Price, decimal TaxRate, bool HasSerials, bool IsArchived);

/// <param name="Price">Only if the piece has a price of its own.</param>
public sealed record PriceListPiece(Guid VariantId, string Serial, decimal? Price);
