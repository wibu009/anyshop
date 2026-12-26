using System.Collections.ObjectModel;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Repairs;

public enum RepairStatus
{
    Received,
    Working,
    WaitingForParts,

    /// <summary>The customer has to agree, for example with the price.</summary>
    WaitingForCustomer,

    /// <summary>The customer does not want it any more. The thing goes back as it is.</summary>
    Declined,
    Ready,
    HandedOver,

    /// <summary>Back with the customer, and not repaired.</summary>
    GivenBack,
}

/// <summary>What somebody brought. All of it is what a person wrote down, and nothing changes the stock.</summary>
/// <param name="Item">What it is, in the words of the shop.</param>
/// <param name="Accessories">What came with it, so nobody looks for a charger later.</param>
/// <param name="Estimate">What it will cost, as far as somebody can say.</param>
public sealed record RepairIntake(
    string CustomerName, string Phone, string PhoneKey, string Item, string? Serial, Guid? OrderLineId, bool IsUnderWarranty, string Fault, string? Accessories, decimal? Estimate,
    DateOnly? PromisedOn, string TrackingHash);

/// <summary>Something of a customer that the shop repairs, from the counter and back (rule 7.12).</summary>
public sealed class Repair
{
    private readonly List<RepairStep> _steps = [];
    private readonly List<RepairPart> _parts = [];

    private Repair()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Such as R-000012. It is on the slip.</summary>
    public string Number { get; private set; } = null!;
    public Guid LocationId { get; private set; }
    public string CustomerName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string PhoneKey { get; private set; } = null!;
    public string Item { get; private set; } = null!;
    public string? Serial { get; private set; }

    /// <summary>The sale of it, if the shop sold it.</summary>
    public Guid? OrderLineId { get; private set; }
    public bool IsUnderWarranty { get; private set; }
    public string Fault { get; private set; } = null!;
    public string? Accessories { get; private set; }
    public decimal? Estimate { get; private set; }
    public DateOnly? PromisedOn { get; private set; }
    public RepairStatus Status { get; private set; }

    /// <summary>The hash of the secret in the customer's link (rule 10.1).</summary>
    public string TrackingHash { get; private set; } = null!;

    /// <summary>The counter sale that paid for it.</summary>
    public Guid? SaleId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>The personal details are gone (rule 10.2).</summary>
    public DateTimeOffset? RemovedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<RepairStep> Steps => _steps;

    /// <summary>What the shop used at its own cost. What the customer pays for is in the sale.</summary>
    public IReadOnlyCollection<RepairPart> Parts => _parts;

    public static Repair TakeIn(Guid id, string number, Guid locationId, RepairIntake intake, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var repair = new Repair
        {
            Id = id, Number = number, LocationId = locationId, CustomerName = intake.CustomerName, Phone = intake.Phone, PhoneKey = intake.PhoneKey, Item = intake.Item, Serial = intake.Serial,
            OrderLineId = intake.OrderLineId, IsUnderWarranty = intake.IsUnderWarranty, Fault = intake.Fault, Accessories = intake.Accessories, Estimate = intake.Estimate, PromisedOn = intake.PromisedOn,
            TrackingHash = intake.TrackingHash, Actor = actor, Fingerprint = fingerprint, CreatedAt = now,
        };
        repair._steps.Add(RepairStep.Create(id, id, RepairStatus.Received, null, actor, now));
        return repair;
    }

    /// <summary>Somebody works on it, or waits for something.</summary>
    /// <param name="stepId">Chosen by the client, so a repeated request changes nothing.</param>
    /// <param name="note">The customer reads it.</param>
    /// <param name="estimate">A new price. Empty leaves the one from before.</param>
    public Result Move(Guid stepId, RepairStatus status, string? note, decimal? estimate, DateOnly? promisedOn, Actor actor, DateTimeOffset now)
    {
        if (_steps.Any(s => s.Id == stepId))
        {
            return Result.Success;
        }

        if (ClosedAt is not null)
        {
            return RepairErrors.Closed;
        }

        if (status is RepairStatus.HandedOver or RepairStatus.GivenBack or RepairStatus.Received)
        {
            return RepairErrors.NotAStep;
        }

        (Status, Estimate, PromisedOn) = (status, estimate ?? Estimate, promisedOn ?? PromisedOn);
        _steps.Add(RepairStep.Create(stepId, Id, status, note, actor, now));
        return Result.Success;
    }

    /// <summary>The customer agrees with the price, or does not.</summary>
    public Result Answer(bool agrees, DateTimeOffset now)
    {
        var answer = agrees ? RepairStatus.Working : RepairStatus.Declined;
        if (Status == answer && _steps.OrderBy(s => s.At).Last().Actor == Actor.Customer)
        {
            return Result.Success;
        }

        return Status != RepairStatus.WaitingForCustomer ? RepairErrors.NothingToAnswer : Move(Guid.CreateVersion7(), answer, null, null, null, Actor.Customer, now);
    }

    public void Use(IEnumerable<RepairPart> parts) => _parts.AddRange(parts);

    /// <summary>The customer has it back.</summary>
    /// <param name="saleId">Empty if it costs nothing.</param>
    /// <param name="reason">Why it costs nothing without a warranty, or why it is not repaired.</param>
    public Result Close(Guid stepId, bool isRepaired, Guid? saleId, string? reason, Actor actor, DateTimeOffset now)
    {
        if (_steps.Any(s => s.Id == stepId))
        {
            return Result.Success;
        }

        if (ClosedAt is not null)
        {
            return RepairErrors.Closed;
        }

        if (isRepaired && Status != RepairStatus.Ready)
        {
            return RepairErrors.NotReady;
        }

        (Status, SaleId, ClosedAt) = (isRepaired ? RepairStatus.HandedOver : RepairStatus.GivenBack, saleId, now);
        _steps.Add(RepairStep.Create(stepId, Id, Status, reason, actor, now));
        return Result.Success;
    }

    /// <summary>The customer lost the slip. The link from before stops working.</summary>
    public Result UseLink(string trackingHash)
    {
        if (ClosedAt is not null)
        {
            return RepairErrors.Closed;
        }

        TrackingHash = trackingHash;
        return Result.Success;
    }

    /// <summary>Only when it is closed. What was repaired and what it cost stays.</summary>
    public Result Forget(DateTimeOffset now)
    {
        if (ClosedAt is null)
        {
            return RepairErrors.StillOpen;
        }

        (CustomerName, Phone, PhoneKey, Fault, Accessories, RemovedAt) = ("Removed", "", "", "", null, RemovedAt ?? now);
        foreach (var step in _steps)
        {
            step.Forget();
        }

        return Result.Success;
    }
}

public sealed class RepairStep
{
    private RepairStep()
    {
    }

    public Guid Id { get; private set; }
    public Guid RepairId { get; private set; }
    public RepairStatus Status { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Actor Actor { get; private set; } = null!;

    internal static RepairStep Create(Guid id, Guid repairId, RepairStatus status, string? note, Actor actor, DateTimeOffset now) =>
        new() { Id = id, RepairId = repairId, Status = status, Note = note, Actor = actor, At = now };

    /// <summary>People write names and numbers into it.</summary>
    internal void Forget() => Note = null;
}

/// <summary>Goods that left the stock for a repair, at their cost. Never edited.</summary>
public sealed class RepairPart
{
    private RepairPart()
    {
    }

    public Guid Id { get; private set; }
    public Guid RepairId { get; private set; }

    /// <summary>The write-off in the stock, with everything that was used at the same time.</summary>
    public Guid WriteOffId { get; private set; }
    public Guid VariantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Serial { get; private set; }
    public decimal Quantity { get; private set; }
    public UnitOfMeasure Unit { get; private set; }

    public static RepairPart Create(Guid repairId, Guid writeOffId, Guid variantId, string name, string? serial, decimal quantity, UnitOfMeasure unit) =>
        new() { Id = Guid.CreateVersion7(), RepairId = repairId, WriteOffId = writeOffId, VariantId = variantId, Name = name, Serial = serial, Quantity = quantity, Unit = unit };
}
