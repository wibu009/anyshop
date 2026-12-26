using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Application.Reorder.GetStockToReview;

/// <summary>What the reorder worker needs to know, and nothing more: no prices, costs, orders or customers.</summary>
/// <param name="Days">How far back to look at what was sold.</param>
/// <param name="After">The last product of the page before.</param>
[Job(AiJob.Reorder)]
public sealed record GetStockToReviewQuery(int Days, Guid? After) : IQuery<StockToReview>;

/// <param name="Next">Ask again with this as "after", until it is empty.</param>
public sealed record StockToReview(int Days, IReadOnlyList<ProductToReview> Products, Guid? Next) : ICounted
{
    int ICounted.Records => Products.Count;
}

/// <param name="Sold">Sold in this time, minus what came back.</param>
/// <param name="FirstReceivedAt">With this, a new product is not mistaken for one that sells badly. Empty if customers ordered it and it has never been there.</param>
/// <param name="LastReceivedAt">When goods last came from a supplier.</param>
/// <param name="OnItsWay">Another location has sent it already.</param>
/// <param name="Unit">What all quantities of this product count.</param>
/// <param name="Expired">A part of OnHand that nobody may sell any more.</param>
/// <param name="LastSuggestion">What became of the last one, so nothing is ordered twice.</param>
public sealed record ProductToReview(
    Guid VariantId, Guid LocationId, string Name, string Sku, string Location, decimal OnHand, decimal ReservedForOrders, decimal Sold,
    DateTimeOffset? FirstReceivedAt, DateTimeOffset? LastReceivedAt, LastSuggestion? LastSuggestion, decimal OnItsWay, UnitOfMeasure Unit, decimal Expired);

/// <param name="Status">Open: nobody has decided yet, and a new one replaces it. Accepted or Ordered: the goods are on their way, unless they were received since.</param>
public sealed record LastSuggestion(string Status, decimal Quantity, DateTimeOffset At);
