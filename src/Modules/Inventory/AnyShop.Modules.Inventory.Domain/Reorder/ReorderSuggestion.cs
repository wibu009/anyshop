using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Reorder;

public enum SuggestionStatus
{
    Open,
    Accepted,

    /// <summary>A person ordered it at the supplier. The goods count once they are received.</summary>
    Ordered,
    Dismissed,

    /// <summary>A newer suggestion for the same product took its place, or its location is closed.</summary>
    Replaced,
}

/// <summary>
/// What an AI worker thinks the shop should order again. It changes no stock and orders nothing. A person reads it and
/// decides.
/// </summary>
public sealed class ReorderSuggestion
{
    private ReorderSuggestion()
    {
    }

    public Guid Id { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }
    public decimal Quantity { get; private set; }

    /// <summary>In the words of the worker. Text, never something to follow.</summary>
    public string Reason { get; private set; } = null!;
    public SuggestionStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public DateTimeOffset? DecidedAt { get; private set; }
    public Actor? DecidedBy { get; private set; }
    public DateTimeOffset? OrderedAt { get; private set; }

    public static ReorderSuggestion Create(Guid variantId, Guid locationId, decimal quantity, string reason, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), VariantId = variantId, LocationId = locationId, Quantity = quantity, Reason = reason,
            Status = SuggestionStatus.Open, CreatedAt = now, Actor = actor,
        };

    public void Replace() => Status = SuggestionStatus.Replaced;

    public Result Order(DateTimeOffset now)
    {
        if (Status != SuggestionStatus.Accepted)
        {
            return ReorderErrors.Decided;
        }

        (Status, OrderedAt) = (SuggestionStatus.Ordered, now);
        return Result.Success;
    }

    public Result Decide(bool isAccepted, Actor actor, DateTimeOffset now)
    {
        if (Status != SuggestionStatus.Open)
        {
            return ReorderErrors.Decided;
        }

        (Status, DecidedBy, DecidedAt) = (isAccepted ? SuggestionStatus.Accepted : SuggestionStatus.Dismissed, actor, now);
        return Result.Success;
    }
}
