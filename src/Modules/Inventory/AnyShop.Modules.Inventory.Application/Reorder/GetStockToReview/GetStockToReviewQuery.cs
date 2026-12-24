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
/// <param name="FirstReceivedAt">With this, a new product is not mistaken for one that sells badly.</param>
/// <param name="HasOpenSuggestion">A person has not decided about an earlier suggestion yet. A new one replaces it.</param>
public sealed record ProductToReview(
    Guid VariantId, Guid LocationId, string Name, string Sku, string Location, decimal OnHand, decimal ReservedForOrders, decimal Sold,
    DateTimeOffset FirstReceivedAt, bool HasOpenSuggestion);
