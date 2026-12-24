using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Reorder.GetReorderSuggestions;

/// <summary>What waits for a decision, and what was decided in the last weeks.</summary>
[Requires(Permission.ReceiveGoods)]
public sealed record GetReorderSuggestionsQuery : IQuery<ReorderSuggestionsResponse>;

/// <param name="MoreOpen">How many open ones are not in the list, because there are too many to show.</param>
public sealed record ReorderSuggestionsResponse(IReadOnlyList<ReorderSuggestionResponse> Suggestions, int MoreOpen);

public sealed record ReorderSuggestionResponse(
    Guid Id, Guid VariantId, Guid LocationId, string Name, string Sku, string Location, decimal OnHand, decimal Reserved, decimal Quantity, string Reason,
    string Status, DateTimeOffset CreatedAt, ActorResponse Actor, DateTimeOffset? DecidedAt, ActorResponse? DecidedBy,
    DateTimeOffset? OrderedAt);
