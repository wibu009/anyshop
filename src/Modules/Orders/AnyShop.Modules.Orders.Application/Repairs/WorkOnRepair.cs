using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Repairs;

namespace AnyShop.Modules.Orders.Application.Repairs;

/// <summary>Says how far a repair is. The customer sees it on the page of the link.</summary>
/// <param name="StepId">Chosen by the client, so a repeated request changes nothing.</param>
/// <param name="Note">The customer reads it.</param>
/// <param name="Estimate">What it costs, as far as somebody can say now. Empty for not known: what counted before does not stay.</param>
/// <param name="PromisedOn">In the same way.</param>
/// <param name="IsUnderWarranty">False if the warranty does not cover it after all. Then the note says why. It never becomes true again.</param>
[Requires(Permission.RepairGoods)]
public sealed record MoveRepairCommand(Guid Id, Guid StepId, string? Status, string? Note, decimal? Estimate, DateOnly? PromisedOn, bool IsUnderWarranty) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

/// <summary>Uses goods from the stock at the cost of the shop, for example under warranty (rule 7.13).</summary>
/// <param name="UseId">Chosen by the client, so nothing is used twice.</param>
[Requires(Permission.RepairGoods)]
public sealed record UseForRepairCommand(Guid Id, Guid UseId, List<UsedGoods>? Goods) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

/// <summary>The customer has it back without paying anything. A paid repair ends with its sale.</summary>
/// <param name="IsRepaired">False if it goes back as it came.</param>
/// <param name="Reason">Why it costs nothing without a warranty, or why it was not repaired.</param>
[Requires(Permission.RepairGoods)]
public sealed record CloseRepairCommand(Guid Id, Guid StepId, bool IsRepaired, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

/// <summary>Makes another link for the customer, for a new slip. The one from before stops working.</summary>
[Requires(Permission.RepairGoods)]
public sealed record NewRepairLinkCommand(Guid Id, string? TrackingToken) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"repair:{Id}";
}

/// <summary>Finds repairs that the current account may work on, and closes the ones that a sale pays for.</summary>
internal sealed class RepairDesk(IRepairRepository repairs, ICurrentAccess access)
{
    public async Task<Result<Repair>> LockAsync(Guid id, CancellationToken ct) => await repairs.LockAsync(id, ct) is { } repair && access.Get().CanUse(repair.LocationId) ? repair : RepairErrors.NotFound;

    /// <summary>For a sale that pays for it. The caller closes it when the sale is there.</summary>
    public async Task<Result<Repair>> LockForSaleAsync(Guid id, Guid locationId, CancellationToken ct)
    {
        var repair = await LockAsync(id, ct);
        return !repair.IsSuccess ? repair
            : repair.Value.ClosedAt is not null ? RepairErrors.Closed
            : repair.Value.LocationId != locationId ? RepairErrors.OtherLocation
            : repair.Value.Status != RepairStatus.Ready ? RepairErrors.NotReady
            : repair;
    }
}

internal sealed class MoveRepairCommandHandler(RepairDesk desk, IRepairRepository repairs, ICurrentActor actor, Currency currency, TimeProvider clock) : ICommandHandler<MoveRepairCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(MoveRepairCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.StepId != Guid.Empty, "stepId", "The step needs an ID.");
        checks.That(Enum.GetNames<RepairStatus>().Contains(command.Status), "status", "Choose what happens now.");
        var note = checks.OptionalText(command.Note, "note", "The note", 500);
        currency.CheckUnitAmount(checks, command.Estimate ?? 0, "estimate", "The estimate");
        checks.That(command.PromisedOn is null or { Year: >= 2000 and <= 2200 }, "promisedOn", "Choose a day.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var repair = await desk.LockAsync(command.Id, ct);
        if (!repair.IsSuccess)
        {
            return repair.Error;
        }

        if (await repairs.IsStepTakenAsync(command.StepId, command.Id, ct))
        {
            return RequestFingerprint.Reused;
        }

        var moved = repair.Value.Move(command.StepId, Enum.Parse<RepairStatus>(command.Status!), note, command.Estimate == 0 ? null : command.Estimate, command.PromisedOn, command.IsUnderWarranty, actor.Get(), clock.GetUtcNow());
        return moved.IsSuccess ? command.Id : moved.Error;
    }
}

internal sealed class UseForRepairCommandHandler(RepairDesk desk, IRepairStock stock) : ICommandHandler<UseForRepairCommand, Guid>
{
    private const int MaxLines = 50;

    public async Task<Result<Guid>> HandleAsync(UseForRepairCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.UseId != Guid.Empty, "useId", "The request needs an ID.");
        var goods = checks.Items(command.Goods, "goods");
        checks.That(goods.Count is > 0 and <= MaxLines, "goods", $"Choose 1 to {MaxLines} products.");
        foreach (var (index, line) in goods.Take(MaxLines).Index())
        {
            if (line.Serial is null)
            {
                Quantity.Check(checks, line.Quantity, $"goods.{index}.quantity");
            }
            else
            {
                checks.That(SerialNumber.IsValid(line.Serial), $"goods.{index}.serial", "This is not a serial number.");
            }
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var repair = await desk.LockAsync(command.Id, ct);
        if (!repair.IsSuccess)
        {
            return repair.Error;
        }

        if (repair.Value.ClosedAt is not null && repair.Value.Parts.All(p => p.WriteOffId != command.UseId))
        {
            return RepairErrors.Closed;
        }

        var used = await stock.UseAsync(command.UseId, repair.Value.LocationId, goods, repair.Value.Number, ct);
        if (!used.IsSuccess)
        {
            return used.Error;
        }

        if (used.Value is not { } taken)
        {
            return command.Id;
        }

        var serials = goods.Where(g => g.Serial is not null).GroupBy(g => g.VariantId).ToDictionary(g => g.Key, g => new Queue<string>(g.Select(x => SerialNumber.Clean(x.Serial!))));
        repair.Value.Use(taken.Select(l => RepairPart.Create(command.Id, command.UseId, l.Variant.Id, l.Variant.Label, l.UnitId is null ? null : serials[l.Variant.Id].Dequeue(), l.Quantity, l.Variant.Unit)));
        return command.Id;
    }
}

internal sealed class CloseRepairCommandHandler(RepairDesk desk, IRepairRepository repairs, ICurrentActor actor, TimeProvider clock) : ICommandHandler<CloseRepairCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CloseRepairCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.StepId != Guid.Empty, "stepId", "The step needs an ID.");
        var reason = checks.OptionalText(command.Reason, "reason", "The reason", 500);
        if (checks.Error is { } error)
        {
            return error;
        }

        var repair = await desk.LockAsync(command.Id, ct);
        if (!repair.IsSuccess)
        {
            return repair.Error;
        }

        if (command.IsRepaired && !repair.Value.IsUnderWarranty && reason is null)
        {
            return RepairErrors.WhyFree;
        }

        if (await repairs.IsStepTakenAsync(command.StepId, command.Id, ct))
        {
            return RequestFingerprint.Reused;
        }

        var closed = repair.Value.Close(command.StepId, command.IsRepaired, saleId: null, reason, actor.Get(), clock.GetUtcNow());
        return closed.IsSuccess ? command.Id : closed.Error;
    }
}

internal sealed class NewRepairLinkCommandHandler(RepairDesk desk) : ICommandHandler<NewRepairLinkCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(NewRepairLinkCommand command, CancellationToken ct)
    {
        if (!TrackingToken.IsValid(command.TrackingToken))
        {
            return Error.InvalidField("trackingToken", "The secret for the link needs 32 random bytes.");
        }

        var repair = await desk.LockAsync(command.Id, ct);
        if (!repair.IsSuccess)
        {
            return repair.Error;
        }

        var changed = repair.Value.UseLink(TrackingToken.Hash(command.TrackingToken!));
        return changed.IsSuccess ? command.Id : changed.Error;
    }
}
