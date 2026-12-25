using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Expenses;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Day">On the document.</param>
/// <param name="Total">With tax.</param>
/// <param name="CashShiftId">Takes the cash out of this drawer now. Without it, somebody did that already.</param>
[Requires(Permission.KeepBooks)]
[PausedInEmergency]
public sealed record WriteExpenseCommand(
    Guid Id, DateOnly? Day, ExpenseKind? Kind, string? Text, string? Partner, string? Document, decimal? Total, decimal? TaxRate, PaidFrom? PaidFrom, Guid? CashShiftId = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

/// <summary>Writes the opposite of an expense that was a mistake.</summary>
[Requires(Permission.KeepBooks)]
[PausedInEmergency]
public sealed record ReverseExpenseCommand(Guid Id, Guid ExpenseId, string? Reason, Guid? CashShiftId = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

/// <summary>The newest day comes first.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GetExpensesQuery(DateOnly? From, DateOnly? To) : IQuery<ExpensesResponse>;

/// <param name="Today">The day of the shop. The computer of a person can be in another time zone.</param>
public sealed record ExpensesResponse(DateOnly From, DateOnly To, DateOnly Today, IReadOnlyList<ExpenseResponse> Expenses);

public sealed record ExpenseResponse(
    Guid Id, DateOnly Day, string Kind, string Text, string? Partner, string? Document, decimal Total, decimal TaxRate, decimal Tax, string PaidFrom, bool MovesCash, Guid? ReversesId, bool IsReversed, DateTimeOffset CreatedAt, ActorResponse Actor);

internal static class BookLock
{
    /// <summary>Nobody writes into a period while somebody closes it.</summary>
    public const string Key = "books";

    public static bool SeesWholeShop(this ICurrentAccess access) => access.Get().LocationIds is null;
}

internal sealed class WriteExpenseCommandHandler(IBookRepository books, IDrawers drawers, ICurrentAccess access, ICurrentActor currentActor, ISettings settings, Currency currency, TimeProvider clock)
    : ICommandHandler<WriteExpenseCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(WriteExpenseCommand command, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Day is { } on && on <= today && on >= today.AddYears(-10), "day", "Choose the day on the document. It cannot be in the future.");
        checks.That(command.Kind is { } kind && Enum.IsDefined(kind), "kind", "Choose what it was for.");
        checks.That(command.PaidFrom is { } from && Enum.IsDefined(from), "paidFrom", "Choose who paid it.");
        var text = checks.Text(command.Text, "text", "The description", 200);
        var partner = checks.OptionalText(command.Partner, "partner", "The name", 200);
        var document = checks.OptionalText(command.Document, "document", "The number", 60);
        currency.CheckUnitAmount(checks, command.Total, "total", "The amount");
        checks.That(command.Total != 0, "total", "The amount must be more than zero.");
        Percentage.Check(checks, command.TaxRate ?? 0, "taxRate", "The tax");
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new { command.Day, Kind = command.Kind.ToString(), text, partner, document, command.Total, TaxRate = command.TaxRate ?? 0, PaidFrom = command.PaidFrom.ToString(), command.CashShiftId });
        if (await books.FindExpenseAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var day = command.Day!.Value;
        if (await books.FindClosedAsync(day, day, ct) is { } closed)
        {
            return BookErrors.Closed(closed);
        }

        var cashShiftId = command.PaidFrom == PaidFrom.Drawer ? command.CashShiftId : null;
        if (cashShiftId is { } shiftId && await drawers.MoveAsync(command.Id, shiftId, -command.Total!.Value, text, ct) is { IsSuccess: false } refused)
        {
            return refused.Error;
        }

        books.Add(Expense.Create(command.Id, day, command.Kind!.Value, text, partner, document, command.Total!.Value, command.TaxRate ?? 0, command.PaidFrom!.Value, currency, currentActor.Get(), fingerprint, clock.GetUtcNow(), cashShiftId));
        return SaveOutcome.Created;
    }
}

internal sealed class ReverseExpenseCommandHandler(IBookRepository books, IDrawers drawers, ICurrentAccess access, ICurrentActor currentActor, ISettings settings, TimeProvider clock) : ICommandHandler<ReverseExpenseCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReverseExpenseCommand command, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new { command.ExpenseId, reason, command.CashShiftId });
        if (await books.FindExpenseAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        if (await books.FindExpenseAsync(command.ExpenseId, ct) is not { } expense)
        {
            return BookErrors.ExpenseNotFound;
        }

        if (expense.ReversesId is not null)
        {
            return BookErrors.IsReversal;
        }

        if (await books.IsReversedAsync(expense.Id, ct))
        {
            return BookErrors.Reversed;
        }

        // The accountant has the closed books already, so the correction belongs to today.
        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        var day = await books.FindClosedAsync(expense.Day, expense.Day, ct) is null ? expense.Day : today;
        if (await books.FindClosedAsync(day, day, ct) is { } closed)
        {
            return BookErrors.Closed(closed);
        }

        if (expense.CashShiftId is not null)
        {
            if (command.CashShiftId is not { } shiftId)
            {
                return BookErrors.NoDrawer;
            }

            var moved = await drawers.MoveAsync(command.Id, shiftId, expense.Total, reason, ct);
            if (!moved.IsSuccess)
            {
                return moved.Error;
            }
        }

        books.Add(expense.Reverse(command.Id, day, reason, currentActor.Get(), fingerprint, clock.GetUtcNow(), expense.CashShiftId is null ? null : command.CashShiftId));
        return SaveOutcome.Created;
    }
}

internal sealed class GetExpensesQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access, ISettings settings, TimeProvider clock) : IQueryHandler<GetExpensesQuery, ExpensesResponse>
{
    public async Task<Result<ExpensesResponse>> HandleAsync(GetExpensesQuery query, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        if (ReportPeriod.Create(await BusinessCalendar.LoadAsync(settings, ct), query.From, query.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        var expenses = await db.Query<Expense>().Where(e => e.Day >= period.From && e.Day <= period.To).OrderByDescending(e => e.Day).ThenByDescending(e => e.CreatedAt).ToListAsync(ct);
        var ids = expenses.ConvertAll(e => (Guid?)e.Id);
        var reversed = await db.Query<Expense>().Where(e => ids.Contains(e.ReversesId)).Select(e => e.ReversesId!.Value).ToListAsync(ct);
        var names = await actorNames.LoadAsync(expenses.Select(e => e.Actor), ct);
        return new ExpensesResponse(period.From, period.To, period.Today, expenses.ConvertAll(e => new ExpenseResponse(
            e.Id, e.Day, e.Kind.ToString(), e.Text, e.Partner, e.Document, e.Total, e.TaxRate, e.Tax, e.PaidFrom.ToString(), e.CashShiftId is not null, e.ReversesId, reversed.Contains(e.Id), e.CreatedAt, names[e.Actor])));
    }
}
