using System.Globalization;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Application.Packs;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Accounting.Application;

/// <summary>Collects the lines of all modules and puts them into the form of a pack.</summary>
internal sealed class BookKeeper(IEnumerable<IBookSource> sources, IOrderNames orders, ISettings settings, Currency currency)
{
    /// <summary>
    /// What closing a period remembers: all sums, the sales of each tax rate, and what was there at the end. All of it comes
    /// straight from the ledgers, so it does not depend on a form.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, decimal>> GetTotalsAsync(ReportPeriod period, CancellationToken ct)
    {
        var lines = await CollectAsync(period.Start, period.End, ct);
        var totals = BookSums.Names.ToDictionary(n => n, n => BookSums.Add(n, lines));
        foreach (var rate in lines.Where(l => l.Book == Book.Sales).GroupBy(l => l.TaxRate))
        {
            totals[$"sales.net {DecimalText.Format(rate.Key)}%"] = rate.Sum(l => l.Net);
        }

        foreach (var account in (await GetOpeningAsync(period.End, ct)).GroupBy(l => l.Account ?? "Goods"))
        {
            totals[$"balance {account.Key}"] = account.Sum(l => l.In - l.Out);
        }

        return totals;
    }

    public async Task<IReadOnlyList<BookLine>> CollectAsync(DateTimeOffset from, DateTimeOffset before, CancellationToken ct)
    {
        var lines = new List<BookLine>();
        foreach (var source in sources)
        {
            lines.AddRange(await source.GetAsync(from, before, ct));
        }

        var sold = await orders.FindOrdersAsync([.. lines.Select(l => l.SourceId).OfType<Guid>().Distinct()], ct);
        var returned = await orders.FindReturnsAsync([.. lines.Select(l => l.ReturnId).OfType<Guid>().Distinct()], ct);
        for (var i = 0; i < lines.Count; i++)
        {
            if ((sold.GetValueOrDefault(lines[i].SourceId ?? Guid.Empty) ?? returned.GetValueOrDefault(lines[i].ReturnId ?? Guid.Empty)) is { } order)
            {
                lines[i] = lines[i] with { Document = order.Number, OrderId = order.OrderId };
            }
        }

        return [.. lines.OrderBy(l => l.At).ThenBy(l => l.Document, StringComparer.Ordinal)];
    }

    public async Task<FilledBooks> FillAsync(BookPack pack, ReportPeriod period, CancellationToken ct)
    {
        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var lines = await CollectAsync(period.Start, period.End, ct);
        var opening = pack.Sheets.Any(s => s.Opening) ? await GetOpeningAsync(period.Start, ct) : [];

        // For what counts above an amount in a year.
        var yearStart = calendar.StartOf(new DateOnly(period.From.Year, 1, 1));
        var earlier = pack.Figures.Any(f => f.Above is not null) && yearStart < period.Start ? await CollectAsync(yearStart, period.Start, ct) : [];
        return new FilledBooks([.. pack.Sheets.Select(s => Fill(pack, s, lines, opening, calendar))], Calculate(pack.Figures, lines, earlier, calendar));
    }

    private async Task<IReadOnlyList<BookLine>> GetOpeningAsync(DateTimeOffset before, CancellationToken ct)
    {
        var opening = new List<BookLine>();
        foreach (var source in sources)
        {
            opening.AddRange(await source.GetOpeningAsync(before, ct));
        }

        return opening;
    }

    private IReadOnlyList<FilledFigure> Calculate(IReadOnlyList<FigureDefinition> figures, IReadOnlyList<BookLine> lines, IReadOnlyList<BookLine> earlier, BusinessCalendar calendar)
    {
        var values = new Dictionary<string, decimal>();
        var result = new List<FilledFigure>();
        foreach (var figure in figures)
        {
            var value = 0m;
            if (figure.Sum is { } sum)
            {
                value = BookSums.Add(sum, lines, figure.TaxRate, figure.Kinds);
                if (figure.Above is { } above)
                {
                    // Every year begins at zero again, also in the middle of a period.
                    var before = BookSums.Add(sum, earlier, figure.TaxRate, figure.Kinds);
                    value = 0;
                    foreach (var year in lines.GroupBy(l => calendar.DayOf(l.At).Year).OrderBy(g => g.Key).Select((g, i) => (Lines: g, Before: i == 0 && earlier.Count > 0 && calendar.DayOf(earlier[0].At).Year == g.Key ? before : 0)))
                    {
                        value += Math.Max(0, year.Before + BookSums.Add(sum, year.Lines, figure.TaxRate, figure.Kinds) - above) - Math.Max(0, year.Before - above);
                    }
                }
            }

            // A chain of percentages can grow over every limit. No shop has such an amount.
            value = Limit(value + (figure.Add ?? []).Sum(k => values[k]) - (figure.Subtract ?? []).Sum(k => values[k]));
            value = figure.Percent is { } percent ? Limit(currency.Round(value * percent / 100)) : value;
            value = figure.NotNegative ? Math.Max(0, value) : value;
            values[figure.Key] = value;
            result.Add(new FilledFigure(figure.Title, value, figure.Note));
        }

        return result;

        static decimal Limit(decimal value) => Math.Clamp(value, -1_000_000_000_000_000_000m, 1_000_000_000_000_000_000m);
    }

    private static FilledSheet Fill(BookPack pack, SheetDefinition sheet, IReadOnlyList<BookLine> all, IReadOnlyList<BookLine> openings, BusinessCalendar calendar)
    {
        bool Fits(BookLine l) => l.Book == sheet.Book && (sheet.Accounts?.Contains(l.Account ?? "") ?? true) && (sheet.Kinds?.Contains(l.Kind) ?? true);

        var lines = all.Where(Fits).ToList();
        // The opening has one kind of its own, so a filter for kinds does not hide it.
        var opening = sheet.Opening ? openings.Where(l => l.Book == sheet.Book && (sheet.Accounts?.Contains(l.Account ?? "") ?? true)).ToList() : [];
        var rows = sheet.By switch
        {
            RowBy.Line => lines.ConvertAll(l => (Lines: new List<BookLine> { l }, Opening: new List<BookLine>())),
            RowBy.Day => Group(l => calendar.DayOf(l.At).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            RowBy.Month => Group(l => calendar.DayOf(l.At).ToString("yyyy-MM", CultureInfo.InvariantCulture)),
            RowBy.TaxRate => Group(l => l.TaxRate.ToString("000.00", CultureInfo.InvariantCulture)),
            RowBy.Kind => Group(l => l.Kind),
            RowBy.Account => GroupWithOpening(l => l.Account ?? ""),
            _ => GroupWithOpening(l => $"{l.Product} {l.VariantId}"),
        };
        // A balance runs through all rows, except where every row is an account or a product of its own.
        var isRunning = sheet.By is not (RowBy.Account or RowBy.Product);
        var (balance, pieces) = isRunning ? (opening.Sum(l => l.In - l.Out), opening.Sum(l => l.QuantityIn - l.QuantityOut)) : (0m, 0m);
        var isMixed = opening.Concat(lines).Select(l => l.Unit).Distinct().Count() > 1;
        var filled = new List<FilledRow>();
        if (isRunning && sheet.Opening)
        {
            filled.Add(new FilledRow([.. sheet.Columns.Select((c, i) => c.Value switch
            {
                ColumnValue.Balance => new Cell(null, balance), ColumnValue.QuantityBalance => new Cell(null, isMixed ? null : pieces), ColumnValue.Text => new Cell(pack.Say("Opening balance"), null), _ => Cell.Empty,
            })], null));
        }

        foreach (var (row, before) in rows)
        {
            if (!isRunning)
            {
                (balance, pieces) = (before.Sum(l => l.In - l.Out), before.Sum(l => l.QuantityIn - l.QuantityOut));
            }

            balance += row.Sum(l => l.In - l.Out);
            pieces += row.Sum(l => l.QuantityIn - l.QuantityOut);
            var number = filled.Count + (isRunning && sheet.Opening ? 0 : 1);
            filled.Add(new FilledRow([.. sheet.Columns.Select(c => Show(c.Value, row.Count > 0 ? row : before, row, number))], sheet.By == RowBy.Line ? row[0].OrderId : null));
        }

        var totals = sheet.Columns.Select(c => Sum(c.Value, lines) is { } sum ? new Cell(null, sum)
            : c.Value == ColumnValue.Balance ? new Cell(null, opening.Concat(lines).Sum(l => l.In - l.Out)) : c.Value == ColumnValue.QuantityBalance ? new Cell(null, Pieces([.. opening, .. lines]))
            : Cell.Empty).ToList();
        return new FilledSheet(sheet.Title, sheet.Note, [.. sheet.Columns.Select(c => c.Title)], filled, totals);

        List<(List<BookLine> Lines, List<BookLine> Opening)> Group(Func<BookLine, string> by) =>
            [.. lines.GroupBy(by).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.ToList(), new List<BookLine>()))];

        List<(List<BookLine> Lines, List<BookLine> Opening)> GroupWithOpening(Func<BookLine, string> by)
        {
            var (now, before) = (lines.ToLookup(by), opening.ToLookup(by));
            return [.. now.Select(g => g.Key).Union(before.Select(g => g.Key)).Order(StringComparer.Ordinal).Select(key => (now[key].ToList(), before[key].ToList()))];
        }

        Cell Show(ColumnValue value, List<BookLine> named, List<BookLine> row, int number)
        {
            var (first, isOne) = (named[0], sheet.By == RowBy.Line);
            return value switch
            {
                ColumnValue.Number => new Cell(null, number),
                ColumnValue.Date => sheet.By is RowBy.Line or RowBy.Day ? new Cell(calendar.DayOf(first.At).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null) : Cell.Empty,
                ColumnValue.Month => new Cell(calendar.DayOf(first.At).ToString("yyyy-MM", CultureInfo.InvariantCulture), null),
                ColumnValue.Document => isOne ? new Cell(first.Document, null) : Cell.Empty,
                ColumnValue.Kind => isOne || sheet.By == RowBy.Kind ? new Cell(pack.Say(first.Kind), null) : Cell.Empty,
                ColumnValue.Text => new Cell(pack.Say(isOne || row.Count == 1 ? first.Text : $"{row.Count} entries"), null),
                ColumnValue.Partner => isOne ? new Cell(first.Partner, null) : Cell.Empty,
                ColumnValue.Account => isOne || sheet.By == RowBy.Account ? new Cell(pack.Say(first.Account), null) : Cell.Empty,
                ColumnValue.Product => isOne || sheet.By == RowBy.Product ? new Cell(first.Product, null) : Cell.Empty,
                ColumnValue.Sku => isOne || sheet.By == RowBy.Product ? new Cell(first.Sku, null) : Cell.Empty,
                ColumnValue.Unit => isOne || sheet.By == RowBy.Product ? new Cell(pack.Say(SignOf(first.Unit)), null) : Cell.Empty,
                ColumnValue.TaxRate => isOne || sheet.By == RowBy.TaxRate ? new Cell(null, first.TaxRate) : Cell.Empty,
                ColumnValue.Balance => new Cell(null, balance),
                ColumnValue.QuantityBalance => new Cell(null, isMixed && isRunning ? null : pieces),
                _ => new Cell(null, Sum(value, row)),
            };
        }
    }

    /// <summary>Nobody can add books and kilograms.</summary>
    private static decimal? Pieces(List<BookLine> lines, Func<BookLine, decimal>? of = null) =>
        lines.Select(l => l.Unit).Distinct().Count() > 1 ? null : lines.Sum(of ?? (l => l.QuantityIn - l.QuantityOut));

    private static string SignOf(UnitOfMeasure unit) => unit switch { UnitOfMeasure.Kilogram => "kg", UnitOfMeasure.Meter => "m", UnitOfMeasure.Liter => "l", _ => "piece" };

    private static decimal? Sum(ColumnValue value, List<BookLine> lines) => value switch
    {
        ColumnValue.Net => lines.Sum(l => l.Net),
        ColumnValue.Tax => lines.Sum(l => l.Tax),
        ColumnValue.Gross => lines.Sum(l => l.Net + l.Tax),
        ColumnValue.Cost => lines.Sum(l => l.Cost),
        ColumnValue.In => lines.Sum(l => l.In),
        ColumnValue.Out => lines.Sum(l => l.Out),
        ColumnValue.QuantityIn => Pieces(lines, l => l.QuantityIn),
        ColumnValue.QuantityOut => Pieces(lines, l => l.QuantityOut),
        _ => null,
    };
}

/// <param name="OrderId">The order that the row is about.</param>
public sealed record FilledRow(IReadOnlyList<Cell> Cells, Guid? OrderId);

public sealed record FilledSheet(string Title, string? Note, IReadOnlyList<string> Columns, IReadOnlyList<FilledRow> Rows, IReadOnlyList<Cell> Totals);

public sealed record FilledFigure(string Title, decimal Amount, string? Note);

internal sealed record FilledBooks(IReadOnlyList<FilledSheet> Sheets, IReadOnlyList<FilledFigure> Figures);
