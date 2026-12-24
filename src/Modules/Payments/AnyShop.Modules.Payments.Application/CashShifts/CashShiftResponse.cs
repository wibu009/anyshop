using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;

namespace AnyShop.Modules.Payments.Application.CashShifts;

/// <param name="Expected">What the drawer should hold now, or should have held when it was counted.</param>
public sealed record CashFlowResponse(
    decimal OpeningFloat, decimal Sales, decimal Refunds, decimal Added, decimal Removed, decimal Expected)
{
    internal static CashFlowResponse From(CashFlow f) => new(f.OpeningFloat, f.Sales, f.Refunds, f.Added, f.Removed, f.Expected);
}

public sealed record CashMovementResponse(
    Guid Id, string Kind, decimal Amount, string Reason, DateTimeOffset CreatedAt, ActorResponse Actor);

/// <param name="Transfers">What customers sent to the bank account at the counter in this shift. It is not in the drawer.</param>
public sealed record CashShiftResponse(
    Guid Id, Guid LocationId, string Register, bool IsOpen, DateTimeOffset OpenedAt, ActorResponse OpenedBy, DateTimeOffset? ClosedAt,
    ActorResponse? ClosedBy, CashFlowResponse Cash, decimal? CountedCash, decimal? Difference, string? ClosingNote,
    IReadOnlyList<CashMovementResponse> Movements, decimal Transfers);
