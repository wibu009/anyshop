using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Money;

/// <summary>Writes down that money went from one account to another, or to a supplier.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Day">In the statement of the bank. Cash always moves today, so it needs none.</param>
/// <param name="Amount">With the fee.</param>
/// <param name="Fee">What a payment gateway kept.</param>
/// <param name="PaidFrom">Only for suppliers.</param>
/// <param name="CashShiftId">The drawer, if cash moves.</param>
[Requires(Permission.KeepBooks, Permission.PaySuppliers)]
[PausedInEmergency]
public sealed record MoveMoneyCommand(
    Guid Id, DateOnly? Day, MoneyMoveKind? Kind, decimal? Amount, decimal? Fee = null, PaidFrom? PaidFrom = null, Guid? SupplierId = null, Guid? CashShiftId = null,
    string? Text = null, string? Document = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

/// <summary>Writes the opposite of an entry that was a mistake.</summary>
/// <param name="CashShiftId">An open drawer, if cash has to go back.</param>
[Requires(Permission.KeepBooks, Permission.PaySuppliers)]
[PausedInEmergency]
public sealed record ReverseMoveCommand(Guid Id, Guid MoveId, string? Reason, Guid? CashShiftId = null) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

/// <summary>What is on every account now, and the entries of some days.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GetMoneyQuery(DateOnly? From, DateOnly? To) : IQuery<MoneyResponse>;

public sealed record MoneyResponse(DateOnly From, DateOnly To, DateOnly Today, IReadOnlyList<AccountBalance> Balances, IReadOnlyList<OpenDebt> Debts, IReadOnlyList<MoneyMoveResponse> Moves);

/// <param name="Account">Cash, Bank, Carrier, Gateway or NoShift.</param>
public sealed record AccountBalance(string Account, decimal Amount);

public sealed record MoneyMoveResponse(
    Guid Id, DateOnly Day, string Kind, decimal Amount, decimal Fee, string? PaidFrom, string? Partner, string? Text, string? Document, bool MovesCash, Guid? ReversesId, bool IsReversed,
    DateTimeOffset CreatedAt, ActorResponse Actor);

/// <summary>The drawers that can take or give cash now.</summary>
[Requires(Permission.KeepBooks, Permission.PaySuppliers)]
public sealed record GetDrawersQuery : IQuery<IReadOnlyList<OpenDrawer>>;

internal sealed class GetDrawersQueryHandler(IDrawers drawers) : IQueryHandler<GetDrawersQuery, IReadOnlyList<OpenDrawer>>
{
    public async Task<Result<IReadOnlyList<OpenDrawer>>> HandleAsync(GetDrawersQuery query, CancellationToken ct) => Result.From(await drawers.GetOpenAsync(ct));
}

internal sealed class MoveMoneyCommandHandler(MoneyDesk desk, IBookRepository books, ISupplierNames suppliers, ICurrentAccess access, ISettings settings, Currency currency, TimeProvider clock)
    : ICommandHandler<MoveMoneyCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(MoveMoneyCommand command, CancellationToken ct)
    {
        var isForSupplier = command.Kind is MoneyMoveKind.SupplierPayment or MoneyMoveKind.SupplierRefund;
        if (!isForSupplier && !access.Get().Has(Permission.KeepBooks))
        {
            return AccessErrors.NotAllowed;
        }

        // Suppliers belong to the whole shop, so whoever may pay them needs no other location.
        if (!access.SeesWholeShop() && !(isForSupplier && access.Get().Has(Permission.PaySuppliers)))
        {
            return BookErrors.WholeShop;
        }

        var movesCash = command.Kind is MoneyMoveKind.CashToBank or MoneyMoveKind.BankToCash || (isForSupplier && command.PaidFrom == PaidFrom.Drawer);
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Kind is { } kind && Enum.IsDefined(kind), "kind", "Choose what happened with the money.");
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount != 0, "amount", "The amount must be more than zero.");
        if (command.Kind == MoneyMoveKind.GatewayPayout)
        {
            currency.CheckUnitAmount(checks, command.Fee ?? 0, "fee", "The fee");
            checks.That((command.Fee ?? 0) <= (command.Amount ?? 0), "fee", "The fee cannot be more than the amount.");
        }

        checks.That(!isForSupplier || (command.PaidFrom is { } from && Enum.IsDefined(from)), "paidFrom", "Choose who paid it.");
        var text = command.Kind is MoneyMoveKind.MoneyIn or MoneyMoveKind.MoneyOut ? checks.Text(command.Text, "text", "The description", 200) : checks.OptionalText(command.Text, "text", "The description", 200);
        var document = checks.OptionalText(command.Document, "document", "The number", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new
        {
            command.Day, Kind = command.Kind.ToString(), command.Amount, command.Fee, PaidFrom = command.PaidFrom?.ToString(), command.SupplierId, command.CashShiftId, text, document,
        });
        if (await books.FindMoveAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        // Only now, because a day can end between a request and its repetition after a lost answer.
        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        if (movesCash && command.Day is not null && command.Day != today)
        {
            return Error.InvalidField("day", "Cash moves today, so the drawer holds the right amount.");
        }

        var day = movesCash ? today : command.Day;
        if (day is null || day > today || day < today.AddYears(-10))
        {
            return Error.InvalidField("day", "Choose the day in the statement of the bank. It cannot be in the future.");
        }

        string? partner = null;
        if (isForSupplier && (command.SupplierId is not { } supplierId || (partner = await suppliers.FindAsync(supplierId, ct)) is null))
        {
            return Error.InvalidField("supplierId", "Choose a supplier.");
        }

        if (movesCash && command.CashShiftId is null)
        {
            return BookErrors.NoDrawer;
        }

        return await desk.WriteAsync(command.Id, day.Value, command.Kind!.Value, command.Amount!.Value, command.Kind == MoneyMoveKind.GatewayPayout ? command.Fee ?? 0 : 0,
            isForSupplier ? command.PaidFrom : null, isForSupplier ? command.SupplierId : null, partner, movesCash ? command.CashShiftId : null, text, document, fingerprint, ct);
    }
}

internal sealed class ReverseMoveCommandHandler(MoneyDesk desk, IBookRepository books, IDrawers drawers, ICurrentAccess access, ISettings settings, TimeProvider clock) : ICommandHandler<ReverseMoveCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReverseMoveCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new { command.MoveId, reason, command.CashShiftId });
        if (await books.FindMoveAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        if (await books.FindMoveAsync(command.MoveId, ct) is not { } move || (move.SupplierId is null && (!access.Get().Has(Permission.KeepBooks) || !access.SeesWholeShop())))
        {
            return BookErrors.MoveNotFound;
        }

        if (move.ReversesId is not null)
        {
            return BookErrors.MoveIsReversal;
        }

        if (await books.IsMoveReversedAsync(move.Id, ct))
        {
            return BookErrors.MoveReversed;
        }

        // The cash that is missing in one drawer must not come out of the books of another shop.
        if (move.CashShiftId is { } from && !await drawers.CanUseAsync(from, ct))
        {
            return BookErrors.MoveNotFound;
        }

        if (move.CashShiftId is not null && command.CashShiftId is null)
        {
            return BookErrors.NoDrawer;
        }

        // Cash goes back today, and closed books stay as they are.
        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        var day = move.CashShiftId is null && await books.FindClosedAsync(move.Day, move.Day, ct) is null ? move.Day : today;
        return await desk.ReverseAsync(move, command.Id, day, move.CashShiftId is null ? null : command.CashShiftId, reason, fingerprint, ct);
    }
}

/// <summary>Writes an entry, and moves the cash through the drawer in the same transaction.</summary>
internal sealed class MoneyDesk(IBookRepository books, IDrawers drawers, ICurrentActor currentActor, TimeProvider clock)
{
    public Task<Result<SaveOutcome>> WriteAsync(
        Guid id, DateOnly day, MoneyMoveKind kind, decimal amount, decimal fee, PaidFrom? paidFrom, Guid? supplierId, string? partner, Guid? cashShiftId, string? text, string? document,
        string fingerprint, CancellationToken ct) =>
        SaveAsync(MoneyMove.Create(id, day, kind, amount, fee, paidFrom, supplierId, partner, cashShiftId, text, document, currentActor.Get(), fingerprint, clock.GetUtcNow()), ct);

    public Task<Result<SaveOutcome>> ReverseAsync(MoneyMove move, Guid id, DateOnly day, Guid? cashShiftId, string reason, string fingerprint, CancellationToken ct) =>
        SaveAsync(move.Reverse(id, day, cashShiftId, reason, currentActor.Get(), fingerprint, clock.GetUtcNow()), ct);

    private async Task<Result<SaveOutcome>> SaveAsync(MoneyMove move, CancellationToken ct)
    {
        if (await books.FindClosedAsync(move.Day, move.Day, ct) is { } closed)
        {
            return BookErrors.Closed(closed);
        }

        if (move.CashShiftId is { } shiftId)
        {
            var moved = await drawers.MoveAsync(move.Id, shiftId, move.CashIn, Describe(move), ct);
            if (!moved.IsSuccess)
            {
                return moved.Error;
            }
        }

        books.Add(move);
        return SaveOutcome.Created;
    }

    /// <summary>The same words in the drawer and in the books.</summary>
    public static string Describe(MoneyMove move)
    {
        var what = move.ReversesId is not null ? "Corrected" : move.Kind switch
        {
            MoneyMoveKind.CashToBank => "Cash taken to the bank",
            MoneyMoveKind.BankToCash => "Cash taken from the bank",
            MoneyMoveKind.GatewayPayout => "The payment gateway paid out",
            MoneyMoveKind.SupplierPayment => "Paid to a supplier",
            MoneyMoveKind.SupplierRefund => "A supplier paid back",
            MoneyMoveKind.MoneyIn => "Money put in",
            _ => "Money taken out",
        };
        var text = move.Text ?? move.Partner;
        return text is null ? what : Shorten($"{what}: {text}", 200);
    }

    /// <summary>Never cuts a sign such as an emoji into two halves, which no database can save.</summary>
    private static string Shorten(string text, int most)
    {
        var end = Math.Min(most, text.Length);
        return end < text.Length && char.IsHighSurrogate(text[end - 1]) ? text[..(end - 1)] : text[..end];
    }
}

internal sealed class GetMoneyQueryHandler(IReadDb db, IEnumerable<IBookSource> sources, IEnumerable<IOpenDebts> openDebts, IActorNames actorNames, ICurrentAccess access, ISettings settings, TimeProvider clock)
    : IQueryHandler<GetMoneyQuery, MoneyResponse>
{
    public async Task<Result<MoneyResponse>> HandleAsync(GetMoneyQuery query, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        if (ReportPeriod.Create(calendar, query.From, query.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        // The same way as the opening balance of tomorrow, so this page and the books never differ.
        var balances = new Dictionary<string, decimal>();
        foreach (var source in sources)
        {
            foreach (var line in (await source.GetOpeningAsync(calendar.StartOf(period.Today.AddDays(1)), ct)).Where(l => l.Book == Book.Money))
            {
                balances[line.Account!] = balances.GetValueOrDefault(line.Account!) + line.In - line.Out;
            }
        }

        var debts = new List<OpenDebt>();
        foreach (var open in openDebts)
        {
            debts.Add(await open.GetAsync(ct));
        }

        var moves = await db.Query<MoneyMove>().Where(m => m.Day >= period.From && m.Day <= period.To).OrderByDescending(m => m.Day).ThenByDescending(m => m.CreatedAt).ToListAsync(ct);
        var ids = moves.ConvertAll(m => (Guid?)m.Id);
        var reversed = await db.Query<MoneyMove>().Where(m => ids.Contains(m.ReversesId)).Select(m => m.ReversesId!.Value).ToListAsync(ct);
        var names = await actorNames.LoadAsync(moves.Select(m => m.Actor), ct);
        return new MoneyResponse(period.From, period.To, period.Today,
            // What is on gift cards is no money that the shop has. It is with the debts.
            [.. MoneyAccounts.All.Where(a => a is not MoneyAccounts.GiftCards).Where(a => a is MoneyAccounts.Cash or MoneyAccounts.Bank || balances.GetValueOrDefault(a) != 0).Select(a => new AccountBalance(a, balances.GetValueOrDefault(a)))],
            [.. debts.Where(d => d.Amount != 0)],
            moves.ConvertAll(m => new MoneyMoveResponse(m.Id, m.Day, m.Kind.ToString(), m.Amount, m.Fee, m.PaidFrom?.ToString(), m.Partner, m.Text, m.Document, m.CashShiftId is not null,
                m.ReversesId, reversed.Contains(m.Id), m.CreatedAt, names[m.Actor])));
    }
}
