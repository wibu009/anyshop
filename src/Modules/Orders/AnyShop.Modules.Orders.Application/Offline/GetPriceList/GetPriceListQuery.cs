using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Orders.Application.Offline.GetPriceList;

/// <summary>Everything a till needs to sell without a connection. It has no costs and no customers in it.</summary>
[Requires(Permission.Sell)]
public sealed record GetPriceListQuery(Guid TillId) : IQuery<TillState>;

/// <param name="PriceList">Only for a till that the owner has allowed.</param>
public sealed record TillState(string Status, string Name, PriceList? PriceList);

/// <param name="GoodUntil">After that, the till must not sell without a connection (rule 8.5).</param>
/// <param name="ReturnEnds">For the receipts, one for each business day on which the till can sell. Empty if goods can always come back.</param>
/// <param name="TransferAccount">Where customers send their money. Only if the shop has one and the signed-in person may take transfers.</param>
/// <param name="ScaleLabels">How the labels of a scale begin, or "Off".</param>
/// <param name="MaxDiscountPercent">What the shop and the role of the signed-in person allow.</param>
public sealed record PriceList(
    string Prefix, Guid LocationId, DateTimeOffset At, DateTimeOffset GoodUntil, bool PricesIncludeTax, decimal MaxDiscountPercent, bool DiscountReasonRequired,
    IReadOnlyList<ReturnEnd> ReturnEnds, string ReceiptHeader, string ReceiptFooter, string ReceiptPaper, IReadOnlyList<PriceListItem> Items, IReadOnlyList<PriceListPiece> Pieces,
    IReadOnlyList<PriceListRule> Rules, int DayStartHour, PayoutAccount? TransferAccount, string ScaleLabels);

/// <summary>A rule of the shop, as it is written in the configuration. The till reads it itself.</summary>
public sealed record PriceListRule(string Key, JsonObject Value);

/// <summary>What was sold before this moment, and after the entry above, can come back until then.</summary>
public sealed record ReturnEnd(DateTimeOffset SoldBefore, DateTimeOffset Until);

public sealed record PriceListItem(
    Guid Id, string ProductName, string Options, string Sku, string? Barcode, decimal Price, decimal TaxRate, bool HasSerials, bool IsArchived, Guid ProductId, string Kind,
    IReadOnlyList<ExtraGroupInfo> Extras, bool HasStock, UnitOfMeasure Unit, bool IsBundle);

/// <param name="Price">Only if the piece has a price of its own.</param>
public sealed record PriceListPiece(Guid VariantId, string Serial, decimal? Price);
