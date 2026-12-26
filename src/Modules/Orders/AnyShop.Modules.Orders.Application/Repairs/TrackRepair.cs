using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Domain.Repairs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>How far the repair is, for the customer.</summary>
/// <param name="Token">The secret from the customer's link.</param>
[Public]
public sealed record TrackRepairQuery(string? Token) : IQuery<TrackedRepair>;

/// <summary>No names of the staff, no costs of the shop, and nothing about who the customer is.</summary>
/// <param name="Estimate">What it will cost. Empty if nobody knows it yet, and under warranty.</param>
/// <param name="CanAnswer">The shop waits until the customer agrees.</param>
public sealed record TrackedRepair(
    string Number, string Item, string Status, bool IsUnderWarranty, string Currency, decimal? Estimate, DateOnly? PromisedOn, DateTimeOffset CreatedAt, bool CanAnswer, IReadOnlyList<TrackedStep> Steps, PickupPlace Place);

/// <param name="Estimate">What the shop said then, if it is not free.</param>
public sealed record TrackedStep(string Status, string? Note, DateTimeOffset At, decimal? Estimate);

/// <summary>The customer agrees with the price, or does not want the repair any more. Safe to repeat.</summary>
/// <param name="Estimate">The price that the customer saw.</param>
[Public]
public sealed record AnswerRepairCommand(string? Token, bool Agrees, decimal? Estimate = null) : ICommand<string>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair-answer:{(TrackingToken.IsValid(Token) ? TrackingToken.Hash(Token!) : "")}";
}

internal sealed class TrackRepairQueryHandler(IReadDb db, IInventory inventory, Currency currency) : IQueryHandler<TrackRepairQuery, TrackedRepair>
{
    public async Task<Result<TrackedRepair>> HandleAsync(TrackRepairQuery query, CancellationToken ct)
    {
        var hash = TrackingToken.IsValid(query.Token) ? TrackingToken.Hash(query.Token!) : null;
        if (hash is null || await db.Query<Repair>().Include(r => r.Steps).SingleOrDefaultAsync(r => r.TrackingHash == hash, ct) is not { } repair)
        {
            return RepairErrors.NotFound;
        }

        var place = await inventory.GetPlaceAsync(repair.LocationId, ct);
        return new TrackedRepair(repair.Number, repair.Item, repair.Status.ToString(), repair.IsUnderWarranty, currency.Code, repair.Estimate, repair.PromisedOn, repair.CreatedAt,
            repair.Status == RepairStatus.WaitingForCustomer, [.. repair.Steps.OrderBy(s => s.At).Select(s => new TrackedStep(s.Status.ToString(), s.Note, s.At, s.Estimate))], new PickupPlace(place.Name, place.Address));
    }
}

internal sealed class AnswerRepairCommandHandler(IReadDb db, IRepairRepository repairs, TimeProvider clock) : ICommandHandler<AnswerRepairCommand, string>
{
    public async Task<Result<string>> HandleAsync(AnswerRepairCommand command, CancellationToken ct)
    {
        var hash = TrackingToken.IsValid(command.Token) ? TrackingToken.Hash(command.Token!) : null;
        if (hash is null || await db.Query<Repair>().Where(r => r.TrackingHash == hash).Select(r => (Guid?)r.Id).SingleOrDefaultAsync(ct) is not { } id)
        {
            return RepairErrors.NotFound;
        }

        var answered = (await repairs.LockAsync(id, ct))!.Answer(command.Agrees, command.Estimate, clock.GetUtcNow());
        return answered.IsSuccess ? "" : answered.Error;
    }
}
