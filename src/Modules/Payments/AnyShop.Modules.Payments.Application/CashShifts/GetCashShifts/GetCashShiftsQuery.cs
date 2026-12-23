using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Payments.Application.CashShifts.GetCashShifts;

/// <param name="Before">The last shift of the previous page; the next page continues after it.</param>
public sealed record GetCashShiftsQuery(bool OpenOnly, Guid? Before) : IQuery<IReadOnlyList<CashShiftSummaryResponse>>;

public sealed record CashShiftSummaryResponse(
    Guid Id, Guid LocationId, string Register, bool IsOpen, DateTimeOffset OpenedAt, ActorResponse OpenedBy, DateTimeOffset? ClosedAt,
    decimal? ExpectedCash, decimal? CountedCash, decimal? Difference);
