using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;

/// <summary>What money came in and went out, and how the cash drawers were counted.</summary>
[Requires(Permission.ViewReports)]
public sealed record GetMoneyReportQuery(DateOnly? From, DateOnly? To, Guid? LocationId) : IQuery<MoneyReport>;

/// <param name="Methods">Money belongs to no location, so it is empty if the person or the report is limited to some of them.</param>
/// <param name="Shifts">The shifts that were closed in this time.</param>
public sealed record MoneyReport(DateOnly From, DateOnly To, DateOnly Today, IReadOnlyList<MoneyOfMethod>? Methods, IReadOnlyList<ClosedShift> Shifts, GiftCardFigures? GiftCards);

/// <summary>Money that the shop owes. What a card paid is no money that came in: that happened when it was sold.</summary>
/// <param name="Spent">Without what went back to cards.</param>
public sealed record GiftCardFigures(decimal Sold, decimal Spent, decimal PaidOut);

public sealed record MoneyOfMethod(string Method, decimal Received, decimal PaidBack);

/// <param name="Difference">Negative if cash was missing.</param>
public sealed record ClosedShift(
    Guid Id, Guid LocationId, string Register, DateTimeOffset OpenedAt, DateTimeOffset ClosedAt, decimal Expected, decimal Counted, decimal Difference);
