using System.Globalization;
using System.Text.Json.Nodes;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Application.Packs;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Books;

/// <summary>Which sets of books there are.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GetBookPacksQuery : IQuery<BookPacksResponse>;

/// <param name="Today">The day of the shop. The computer of a person can be in another time zone.</param>
public sealed record BookPacksResponse(DateOnly Today, IReadOnlyList<PackResponse> Packs, IReadOnlyList<UnreadablePack> Unreadable);

public sealed record UnreadablePack(string Key, string Problem);

/// <param name="Definition">To copy and change it.</param>
public sealed record PackResponse(string Key, string Name, string? Country, string Period, string? About, IReadOnlyList<string> Sources, bool IsOwn, bool HasOriginal, JsonObject Definition);

/// <summary>The books of some days in the form of a pack.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GetBooksQuery(string? Pack, DateOnly? From, DateOnly? To) : IQuery<BooksResponse>;

/// <param name="Notice">Nobody has verified the form. People read it before every number.</param>
/// <param name="LocalNotice">The same in the language of the country.</param>
/// <param name="Closed">Every closed period that has one of these days.</param>
public sealed record BooksResponse(
    string Pack, DateOnly From, DateOnly To, DateOnly Today, string Currency, string Notice, string? LocalNotice, IReadOnlyList<FilledFigure> Figures, IReadOnlyList<SheetResponse> Sheets, IReadOnlyList<ClosedState> Closed);

/// <param name="RowCount">All of them. The page only shows the first ones, and the file has all.</param>
public sealed record SheetResponse(string Title, string? Note, IReadOnlyList<string> Columns, IReadOnlyList<FilledRow> Rows, int RowCount, IReadOnlyList<Cell> Totals);

/// <param name="Changes">What is different from the moment of closing, about all days of the closed period.</param>
public sealed record ClosedState(Guid Id, DateOnly From, DateOnly To, DateTimeOffset ClosedAt, IReadOnlyList<LateChange> Changes);

public sealed record LateChange(string Name, decimal Then, decimal Now);

/// <summary>The same as a file for a spreadsheet, with every row.</summary>
[Requires(Permission.KeepBooks)]
[PausedInEmergency]
public sealed record DownloadBooksCommand(string? Pack, DateOnly? From, DateOnly? To) : ICommand<BookFile>;

public sealed record BookFile(string Name, byte[] Content);

internal static class BookNotice
{
    public const string Text = "This form is only a suggestion. Nobody has verified that it is an official form, or that its rates are right and up to date. Let an accountant or auditor check everything before you "
        + "hand anything in. The numbers come straight from the records of this shop.";
}

internal sealed class GetBookPacksQueryHandler(PackLibrary library, ISettings settings, TimeProvider clock) : IQueryHandler<GetBookPacksQuery, BookPacksResponse>
{
    public async Task<Result<BookPacksResponse>> HandleAsync(GetBookPacksQuery query, CancellationToken ct) => new BookPacksResponse(
        (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow()),
        [.. (await library.GetAsync(ct)).Select(p => new PackResponse(p.Key, p.Pack.Name, p.Pack.Country, p.Pack.Period, p.Pack.About, p.Pack.Sources ?? [], p.IsOwn, p.HasOriginal, p.Written))],
        [.. (await library.GetUnreadableAsync(ct)).Select(u => new UnreadablePack(u.Key, u.Problem))]);
}

internal sealed class GetBooksQueryHandler(PackLibrary library, BookKeeper keeper, IBookRepository books, ICurrentAccess access, ISettings settings, Currency currency, TimeProvider clock)
    : IQueryHandler<GetBooksQuery, BooksResponse>
{
    private const int MostRows = 100;

    public async Task<Result<BooksResponse>> HandleAsync(GetBooksQuery query, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        if ((await library.GetAsync(ct)).SingleOrDefault(p => p.Key == query.Pack) is not { } known)
        {
            return BookErrors.NoPack;
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        if (ReportPeriod.Create(calendar, query.From, query.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        var filled = await keeper.FillAsync(known.Pack, period, ct);
        var states = new List<ClosedState>();
        foreach (var closed in await books.ListClosedAsync(period.From, period.To, ct))
        {
            // About its own days, whatever somebody looks at: a quarter can have a month that is closed.
            var now = await keeper.GetTotalsAsync(ReportPeriod.Of(calendar, closed.From, closed.To, period.Today), ct);
            states.Add(new ClosedState(closed.Id, closed.From, closed.To, closed.ClosedAt,
                [.. closed.Totals.Keys.Union(now.Keys).Order(StringComparer.Ordinal).Select(k => new LateChange(k, closed.Totals.GetValueOrDefault(k), now.GetValueOrDefault(k))).Where(c => c.Then != c.Now)]));
        }

        return new BooksResponse(known.Pack.Name, period.From, period.To, period.Today, currency.Code, BookNotice.Text, known.Pack.Notice, filled.Figures,
            [.. filled.Sheets.Select(s => new SheetResponse(s.Title, s.Note, s.Columns, [.. s.Rows.Take(MostRows)], s.Rows.Count, s.Totals))], states);
    }
}

internal sealed class DownloadBooksCommandHandler(
    PackLibrary library, BookKeeper keeper, ICurrentAccess access, IActorNames actorNames, ICurrentActor currentActor, IAuditLog audit, IUnitOfWork unitOfWork, ISettings settings, Currency currency, TimeProvider clock)
    : ICommandHandler<DownloadBooksCommand, BookFile>
{
    public async Task<Result<BookFile>> HandleAsync(DownloadBooksCommand command, CancellationToken ct)
    {
        if (!access.SeesWholeShop())
        {
            return BookErrors.WholeShop;
        }

        if ((await library.GetAsync(ct)).SingleOrDefault(p => p.Key == command.Pack) is not { } known)
        {
            return BookErrors.NoPack;
        }

        var (calendar, now, pack) = (await BusinessCalendar.LoadAsync(settings, ct), clock.GetUtcNow(), known.Pack);
        if (ReportPeriod.Create(calendar, command.From, command.To, now) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        var filled = await keeper.FillAsync(pack, period, ct);
        if (filled.Sheets.Any(s => s.Rows.Count > Workbook.MostRows - 10))
        {
            return BookErrors.TooLong;
        }

        var (days, shop) = ($"{period.From:yyyy-MM-dd} to {period.To:yyyy-MM-dd}", await settings.GetAsync(ShopFormat.Name, ct));
        var who = (await actorNames.LoadAsync([currentActor.Get()], ct))[currentActor.Get()].Name;
        Workbook.Row Line(string text, int style = 0) => new([new Cell(text, null)], style);
        List<Workbook.Row> about =
        [
            Line(shop, 1), Line(pack.Name, 1), Line(days), Line($"All amounts are in {currency.Code}. Days follow the clock of the shop, {calendar.Zone.Id}."), Line(""), Line(BookNotice.Text, 1),
            .. pack.Notice is { } notice ? [Line(notice, 1)] : Array.Empty<Workbook.Row>(), .. pack.About is { } text ? [Line(text)] : Array.Empty<Workbook.Row>(), Line(""),
            Line($"Made on {TimeZoneInfo.ConvertTime(now, calendar.Zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} by {who}, with AnyShop."),
            .. (pack.Sources ?? []).Select(s => Line($"Source of the form: {s}")),
        ];
        List<Workbook.Sheet> sheets = [new("About", about)];
        if (filled.Figures.Count > 0)
        {
            sheets.Add(new Workbook.Sheet("Summary", [Line(pack.Name, 1), Line(BookNotice.Text), new Workbook.Row([new Cell("", null), new Cell(currency.Code, null), new Cell("", null)], 1),
                .. filled.Figures.Select(f => new Workbook.Row([new Cell(f.Title, null), new Cell(null, f.Amount), new Cell(f.Note, null)]))]));
        }

        sheets.AddRange(filled.Sheets.Select(s => new Workbook.Sheet(s.Title,
            [Line($"{s.Title}, {days}", 1), Line(s.Note is null ? BookNotice.Text : $"{BookNotice.Text} {s.Note}"), new Workbook.Row([.. s.Columns.Select(c => new Cell(c, null))], 1), .. s.Rows.Select(r => new Workbook.Row(r.Cells)), new Workbook.Row(s.Totals, 1)])));
        audit.Record(new AuditEvent("books.downloaded", "Books", known.Key, $"Downloaded the books \"{pack.Name}\", {days}"));
        await unitOfWork.SaveChangesAsync(ct);
        return new BookFile($"{known.Key} {days}.xlsx", Workbook.Write(sheets));
    }
}
