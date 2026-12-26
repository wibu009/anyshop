using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Reviews;

public enum ReviewStatus
{
    /// <summary>Only the customer sees it.</summary>
    Waiting,
    Approved,
    Rejected,
}

/// <summary>What a customer says about a product that they bought (rule 10.13). There is one for each product of an order.</summary>
public sealed class ProductReview
{
    private ProductReview()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid OrderId { get; private set; }

    /// <summary>1 to 5.</summary>
    public int Rating { get; private set; }
    public string? Text { get; private set; }

    /// <summary>What others see. The customer chooses it.</summary>
    public string Name { get; private set; } = null!;
    public ReviewStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Actor? DecidedBy { get; private set; }

    public static ProductReview Write(Guid productId, Guid orderId, int rating, string? text, string name, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), ProductId = productId, OrderId = orderId, Rating = rating, Text = text, Name = name, CreatedAt = now };

    /// <summary>Other words need another look.</summary>
    public void Change(int rating, string? text, string name, DateTimeOffset now)
    {
        if ((Rating, Text, Name) == (rating, text, name))
        {
            return;
        }

        (Rating, Text, Name, Status, CreatedAt, DecidedAt, DecidedBy) = (rating, text, name, ReviewStatus.Waiting, now, null, null);
    }

    public void Decide(bool isApproved, Actor actor, DateTimeOffset now) => (Status, DecidedAt, DecidedBy) = (isApproved ? ReviewStatus.Approved : ReviewStatus.Rejected, now, actor);

    /// <summary>The words and the name go away. The number says nothing about a person.</summary>
    public void Forget() => (Text, Name, Status) = (null, "", Status == ReviewStatus.Waiting ? ReviewStatus.Rejected : Status);
}

/// <summary>Whatever it returns is locked until the transaction ends.</summary>
public interface IReviewRepository
{
    Task<ProductReview?> LockAsync(Guid id, CancellationToken ct);
    Task<ProductReview?> LockAsync(Guid orderId, Guid productId, CancellationToken ct);
    Task<IReadOnlyList<ProductReview>> LockOfOrderAsync(Guid orderId, CancellationToken ct);
    void Add(ProductReview review);
}
