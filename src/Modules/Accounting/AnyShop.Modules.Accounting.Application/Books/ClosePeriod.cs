using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Books;

/// <summary>Somebody checked the books of these days. Nobody writes expenses into them any more.</summary>
[Requires(Permission.KeepBooks)]
public sealed record ClosePeriodCommand(Guid Id, DateOnly? From, DateOnly? To) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

/// <summary>Opens closed books again, for a mistake that has to be corrected in them.</summary>
[Requires(Permission.KeepBooks)]
[PausedInEmergency]
public sealed record OpenPeriodCommand(Guid Id, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => BookLock.Key;
}

[Requires(Permission.KeepBooks)]
public sealed record GetPeriodsQuery : IQuery<IReadOnlyList<PeriodResponse>>;

public sealed record PeriodResponse(Guid Id, DateOnly From, DateOnly To, DateTimeOffset ClosedAt, ActorResponse ClosedBy, DateTimeOffset? OpenedAt, ActorResponse? OpenedBy, string? OpenedWhy);

internal sealed class ClosePeriodCommandHandler(BookKeeper keeper, IBookRepository books, ICurrentAccess access, ICurrentActor currentActor, IAuditLog audit, ISettings settings, TimeProvider clock)
    : ICommandHandler<ClosePeriodCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ClosePeriodCommand command, CancellationToken ct)
    {
        if (!currentActor.Get().IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        if (command.Id == Guid.Empty || command.From is null || command.To is null
            || ReportPeriod.Create(await BusinessCalendar.LoadAsync(settings, ct), command.From, command.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        if (await books.FindPeriodAsync(command.Id, ct) is { } existing)
        {
            // The browser sends it again after a lost answer.
            return (existing.From, existing.To, existing.OpenedAt) == (period.From, period.To, null) ? existing.Id : Common.Application.Idempotency.RequestFingerprint.Reused;
        }

        if (period.To >= period.Today)
        {
            return BookErrors.NotOver;
        }

        if (await books.FindClosedAsync(period.From, period.To, ct) is { } closed)
        {
            return BookErrors.Closed(closed);
        }

        var totals = await keeper.GetTotalsAsync(period, ct);
        books.Add(ClosedPeriod.Create(command.Id, period.From, period.To, new Dictionary<string, decimal>(totals), currentActor.Get(), clock.GetUtcNow()));
        audit.Record(new AuditEvent("books.closed", "Books", command.Id.ToString(), $"Closed the books from {period.From:yyyy-MM-dd} to {period.To:yyyy-MM-dd}") { After = totals });
        return command.Id;
    }
}

internal sealed class OpenPeriodCommandHandler(IBookRepository books, ICurrentAccess access, ICurrentActor currentActor, IAuditLog audit, TimeProvider clock) : ICommandHandler<OpenPeriodCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(OpenPeriodCommand command, CancellationToken ct)
    {
        if (!currentActor.Get().IsHuman)
        {
            return AccessErrors.PeopleOnly;
        }

        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        var checks = new InputChecks();
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await books.FindPeriodAsync(command.Id, ct) is not { } period)
        {
            return BookErrors.PeriodNotFound;
        }

        if (period.OpenedAt is null)
        {
            period.Open(reason, currentActor.Get(), clock.GetUtcNow());
            audit.Record(new AuditEvent("books.opened", "Books", period.Id.ToString(), $"Opened the books from {period.From:yyyy-MM-dd} to {period.To:yyyy-MM-dd} again: {reason}"));
        }

        return period.Id;
    }
}

internal sealed class GetPeriodsQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access) : IQueryHandler<GetPeriodsQuery, IReadOnlyList<PeriodResponse>>
{
    public async Task<Result<IReadOnlyList<PeriodResponse>>> HandleAsync(GetPeriodsQuery query, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        var periods = await db.Query<ClosedPeriod>().OrderByDescending(p => p.From).ThenByDescending(p => p.ClosedAt).Take(200).ToListAsync(ct);
        var names = await actorNames.LoadAsync([.. periods.Select(p => p.ClosedBy), .. periods.Select(p => p.OpenedBy).OfType<Actor>()], ct);
        return periods.ConvertAll(p => new PeriodResponse(p.Id, p.From, p.To, p.ClosedAt, names[p.ClosedBy], p.OpenedAt, p.OpenedBy is null ? null : names[p.OpenedBy], p.OpenedWhy));
    }
}
