using AnyShop.Modules.Orders.Domain.Online;
using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Reviews;

/// <summary>What others say about a product. Only what somebody of the shop has approved.</summary>
[Public]
public sealed record GetReviewsQuery(Guid ProductId, int Page) : IQuery<ReviewsResponse>;

/// <param name="Average">With one decimal place. 0 without reviews.</param>
public sealed record ReviewsResponse(decimal Average, int Count, IReadOnlyList<ShownReview> Reviews);

public sealed record ShownReview(int Rating, string? Text, string Name, DateTimeOffset CreatedAt);

/// <summary>A customer writes about a product of an own order, or changes it. Others see it when somebody of the shop has read it.</summary>
/// <param name="Token">The secret of the order. It proves that they bought the product.</param>
[Public]
public sealed record WriteReviewCommand(string? Token, Guid ProductId, int? Rating, string? Text, string? Name) : ICommand<string>;

/// <summary>What customers wrote, for whoever decides about it.</summary>
/// <param name="Waiting">Only what nobody has decided yet. Otherwise everything, the newest first.</param>
[Requires(Permission.ManageProducts)]
public sealed record GetReviewsToReadQuery(bool Waiting) : IQuery<IReadOnlyList<ReviewToRead>>;

public sealed record ReviewToRead(Guid Id, string Product, Guid OrderId, string OrderNumber, int Rating, string? Text, string Name, string Status, DateTimeOffset CreatedAt, ActorResponse? DecidedBy);

/// <param name="WrittenAt">Of the review that the person has read. Refused if the customer has changed anything in the meantime.</param>
[Requires(Permission.ManageProducts)]
public sealed record DecideReviewCommand(Guid Id, bool IsApproved, DateTimeOffset? WrittenAt) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"review:{Id}";
}

internal static class ReviewErrors
{
    public static readonly Error Off = Error.Conflict("reviews_off", "The shop takes no reviews at the moment.");

    public static readonly Error NotBought = Error.Conflict("not_bought", "You can write about a product as soon as you have it.");

    public static readonly Error NotFound = Error.NotFound("This review does not exist.");

    public static readonly Error Changed = Error.Conflict("review_changed", "The customer has changed this review. Read it again.");
}

/// <summary>Which products of an order the customer can write about, and what all customers together say.</summary>
internal sealed class ReviewDesk(IReadDb db) : IProductRatings
{
    /// <summary>The customer has it, and did not bring all of it back. Whoever was forgotten (rule 10.2) says nothing any more.</summary>
    public async Task<IReadOnlyCollection<Guid>> GetVariantsToReviewAsync(Order order, CancellationToken ct)
    {
        if (order.Status == OrderStatus.Cancelled || order.FulfillmentStatus != FulfillmentStatus.Fulfilled || order.IsOnTheWay || await db.Query<OrderContact>().AnyAsync(c => c.OrderId == order.Id && c.RemovedAt != null, ct))
        {
            return [];
        }

        var returned = await db.Query<Return>().Where(r => r.OrderId == order.Id).SelectMany(r => r.Lines).GroupBy(l => l.OrderLineId).Select(g => new { g.Key, Quantity = g.Sum(l => l.Quantity) }).ToDictionaryAsync(g => g.Key, g => g.Quantity, ct);
        return [.. order.Lines.Where(l => returned.GetValueOrDefault(l.Id) < l.Quantity).Select(l => l.VariantId).Distinct()];
    }

    public async Task<IReadOnlyDictionary<Guid, ProductRating>> GetAsync(IReadOnlyCollection<Guid> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, ProductRating>.Empty;
        }

        var found = await db.Query<ProductReview>().Where(r => productIds.Contains(r.ProductId) && r.Status == ReviewStatus.Approved).GroupBy(r => r.ProductId)
            .Select(g => new { g.Key, Sum = g.Sum(r => r.Rating), Count = g.Count() }).ToListAsync(ct);
        return found.ToDictionary(g => g.Key, g => new ProductRating(decimal.Round((decimal)g.Sum / g.Count, 1, MidpointRounding.AwayFromZero), g.Count));
    }
}

internal sealed class GetReviewsQueryHandler(IReadDb db, ReviewDesk desk, ISettings settings) : IQueryHandler<GetReviewsQuery, ReviewsResponse>
{
    private const int PageSize = 10;

    public async Task<Result<ReviewsResponse>> HandleAsync(GetReviewsQuery query, CancellationToken ct)
    {
        if (!await settings.GetAsync(ShopFormat.UsesReviews, ct) || (await desk.GetAsync([query.ProductId], ct)).GetValueOrDefault(query.ProductId) is not { } rating)
        {
            return new ReviewsResponse(0, 0, []);
        }

        return new ReviewsResponse(rating.Average, rating.Count, await db.Query<ProductReview>().Where(r => r.ProductId == query.ProductId && r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip((Math.Clamp(query.Page, 1, 1000) - 1) * PageSize).Take(PageSize).Select(r => new ShownReview(r.Rating, r.Text, r.Name, r.CreatedAt)).ToListAsync(ct));
    }
}

internal sealed class WriteReviewCommandHandler(IReadDb db, ReviewDesk desk, IOrderRepository orders, IReviewRepository reviews, ICatalog catalog, ISettings settings, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<WriteReviewCommand, string>
{
    public async Task<Result<string>> HandleAsync(WriteReviewCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.Rating is >= 1 and <= 5, "rating", "Choose one to five stars.");
        var text = checks.OptionalText(command.Text, "text", "The review", 2000);
        var name = checks.Text(command.Name, "name", "The name", 60);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await settings.GetAsync(ShopFormat.UsesReviews, ct))
        {
            return ReviewErrors.Off;
        }

        // The number and the phone number of a parcel are not enough to speak for its customer.
        if (await TrackOrderQueryHandler.FindAsync(db, command.Token, ct) is not { } found || !TrackOrderQueryHandler.IsOwn(found, command.Token))
        {
            return WebShopErrors.TrackingNotFound;
        }

        return await unitOfWork.InTransactionAsync<string>($"reviews:{found.Id}", async () =>
        {
            // Locked, because somebody may forget the customer at this moment.
            var order = (await orders.LockAsync(found.Id, ct))!;
            var variants = await catalog.GetVariantsAsync(await desk.GetVariantsToReviewAsync(order, ct), ct);
            if (!variants.IsSuccess || variants.Value.Values.All(v => v.ProductId != command.ProductId))
            {
                return ReviewErrors.NotBought;
            }

            var now = clock.GetUtcNow();
            // Locked too, because somebody may decide about the old words at this moment.
            if (await reviews.LockAsync(order.Id, command.ProductId, ct) is { } known)
            {
                known.Change(command.Rating!.Value, text, name, now);
            }
            else
            {
                reviews.Add(ProductReview.Write(command.ProductId, order.Id, command.Rating!.Value, text, name, now));
            }

            await unitOfWork.SaveChangesAsync(ct);
            return "";
        }, ct);
    }
}

internal sealed class GetReviewsToReadQueryHandler(IReadDb db, ICatalog catalog, IActorNames actorNames) : IQueryHandler<GetReviewsToReadQuery, IReadOnlyList<ReviewToRead>>
{
    private const int Most = 200;

    public async Task<Result<IReadOnlyList<ReviewToRead>>> HandleAsync(GetReviewsToReadQuery query, CancellationToken ct)
    {
        var all = db.Query<ProductReview>().Where(r => !query.Waiting || r.Status == ReviewStatus.Waiting);
        var found = await (query.Waiting ? all.OrderBy(r => r.CreatedAt) : all.OrderByDescending(r => r.CreatedAt)).Take(Most)
            .Join(db.Query<Order>(), r => r.OrderId, o => o.Id, (r, o) => new { Review = r, o.Number }).ToListAsync(ct);
        var products = await catalog.GetProductNamesAsync([.. found.Select(f => f.Review.ProductId).Distinct()], ct);
        var names = await actorNames.LoadAsync(found.Select(f => f.Review.DecidedBy).OfType<Actor>(), ct);
        return Result.From<IReadOnlyList<ReviewToRead>>(found.ConvertAll(f => new ReviewToRead(f.Review.Id, products.GetValueOrDefault(f.Review.ProductId, ""), f.Review.OrderId, f.Number, f.Review.Rating, f.Review.Text, f.Review.Name,
            f.Review.Status.ToString(), f.Review.CreatedAt, f.Review.DecidedBy is { } actor ? names[actor] : null)));
    }
}

internal sealed class DecideReviewCommandHandler(IReviewRepository reviews, ICurrentActor actor, IAuditLog audit, TimeProvider clock) : ICommandHandler<DecideReviewCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DecideReviewCommand command, CancellationToken ct)
    {
        if (await reviews.LockAsync(command.Id, ct) is not { } review)
        {
            return ReviewErrors.NotFound;
        }

        if (command.WrittenAt != review.CreatedAt)
        {
            return ReviewErrors.Changed;
        }

        review.Decide(command.IsApproved, actor.Get(), clock.GetUtcNow());
        audit.Record(new AuditEvent("review.decided", "ProductReview", review.Id.ToString(), command.IsApproved ? "Approved a review of a customer" : "Rejected a review of a customer"));
        return command.Id;
    }
}
