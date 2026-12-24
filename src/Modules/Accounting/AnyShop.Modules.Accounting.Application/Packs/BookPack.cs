using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AnyShop.Modules.Accounting.Contracts;

namespace AnyShop.Modules.Accounting.Application.Packs;

/// <summary>
/// How the accountants of a country want to see the books: sheets with columns, and figures such as a tax. It is only data,
/// so a new country, another rate or a form of one's own needs no code.
/// </summary>
/// <param name="Country">Two letters, or empty for everywhere.</param>
/// <param name="Period">How often people usually hand it in: month, quarter or year.</param>
/// <param name="About">For whom it is, and what to know.</param>
/// <param name="Notice">In the language of the country: nobody has verified this form.</param>
/// <param name="Sources">Where the form and the rates come from.</param>
public sealed record BookPack(
    string Name, string? Country, string Period, string? About, string? Notice, IReadOnlyList<string>? Sources, IReadOnlyList<SheetDefinition> Sheets, IReadOnlyList<FigureDefinition> Figures);

/// <param name="Book">Which lines it shows.</param>
/// <param name="By">One row for each line, or added up by day, month, taxRate, kind, account or product.</param>
/// <param name="Accounts">Only these accounts of money.</param>
/// <param name="Kinds">Only these kinds of lines.</param>
/// <param name="Opening">Begin with what was there before.</param>
public sealed record SheetDefinition(
    string Title, Book Book, RowBy By, IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<string>? Accounts = null, IReadOnlyList<string>? Kinds = null, bool Opening = false);

public sealed record ColumnDefinition(string Title, ColumnValue Value);

public enum RowBy
{
    Line,
    Day,
    Month,
    TaxRate,
    Kind,
    Account,
    Product,
}

public enum ColumnValue
{
    Number,
    Date,
    Month,
    Document,
    Kind,
    Text,
    Partner,
    Account,
    Product,
    Sku,
    Net,
    TaxRate,
    Tax,
    Gross,
    In,
    Out,
    Balance,
    QuantityIn,
    QuantityOut,
    QuantityBalance,
}

/// <summary>One number. It starts from a sum of the books or from earlier figures, and then takes a part of it.</summary>
/// <param name="Key">Later figures use it.</param>
/// <param name="Sum">Such as <c>sales.net</c>. See <see cref="BookSums.Names"/>.</param>
/// <param name="TaxRate">Only lines with this rate.</param>
/// <param name="Kinds">Only these kinds of lines.</param>
/// <param name="Above">Only what goes over this amount since the beginning of the year.</param>
/// <param name="Percent">Only this part of it.</param>
/// <param name="Note">What somebody has to check.</param>
public sealed record FigureDefinition(
    string Key, string Title, string? Sum = null, IReadOnlyList<string>? Add = null, IReadOnlyList<string>? Subtract = null, decimal? TaxRate = null, IReadOnlyList<string>? Kinds = null,
    decimal? Above = null, decimal? Percent = null, bool NotNegative = false, string? Note = null);

internal static class PackFile
{
    /// <summary>Unknown fields are mistakes.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Null, with the reasons, if something is wrong.</summary>
    public static BookPack? Read(JsonObject item, List<string> problems)
    {
        BookPack pack;
        try
        {
            pack = item.Deserialize<BookPack>(Options)!;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            problems.Add($"This is not a set of books: look at {(e as JsonException)?.Path ?? "its fields"}.");
            return null;
        }

        var before = problems.Count;
        Check(pack.Name?.Trim() is { Length: > 0 and <= 120 }, "Give it a name of at most 120 characters.");
        Check(pack.Period is "month" or "quarter" or "year", "The period is month, quarter or year.");
        Check(pack.Sheets is { Count: > 0 and <= 20 }, "It needs 1 to 20 sheets.");
        Check(pack.Figures is { Count: <= 60 }, "It needs a list of at most 60 figures, which may be empty.");
        foreach (var sheet in pack.Sheets ?? [])
        {
            Check(sheet.Title?.Trim() is { Length: > 0 and <= 120 }, "Every sheet needs a title of at most 120 characters.");
            Check(sheet.Columns is { Count: > 0 and <= 30 } && sheet.Columns.All(c => c.Title is { Length: <= 120 }), $"The sheet \"{sheet.Title}\" needs 1 to 30 columns with titles.");
            Check(!sheet.Opening || sheet.Book is Book.Money or Book.Goods, $"The sheet \"{sheet.Title}\" can only begin with an opening balance if it is about money or goods.");
            Check(sheet.Accounts is null || sheet.Book == Book.Money, $"The sheet \"{sheet.Title}\" is not about money, so it has no accounts.");
        }

        var known = new HashSet<string>();
        foreach (var figure in pack.Figures ?? [])
        {
            Check(figure.Key is { Length: > 0 and <= 40 } && !known.Contains(figure.Key), $"The figure \"{figure.Title}\" needs a key of its own.");
            Check(figure.Title?.Trim() is { Length: > 0 and <= 200 }, "Every figure needs a title of at most 200 characters.");
            Check(figure.Sum is null || BookSums.Names.Contains(figure.Sum), $"There is no sum \"{figure.Sum}\". Use one of: {string.Join(", ", BookSums.Names)}.");
            Check(figure.Sum is not null || figure.Add is { Count: > 0 }, $"The figure \"{figure.Title}\" needs a sum, or other figures to add.");
            Check((figure.Add ?? []).Concat(figure.Subtract ?? []).All(known.Contains), $"The figure \"{figure.Title}\" can only use figures that come before it.");
            Check(figure.Percent is null or (>= -1000 and <= 1000), $"The percentage of \"{figure.Title}\" makes no sense.");
            Check(figure.Above is null || (figure.Sum is not null && figure.Above >= 0), $"\"{figure.Title}\" can only count above an amount if it begins with a sum.");
            known.Add(figure.Key ?? "");
        }

        return problems.Count > before ? null : pack;

        void Check(bool isRight, string message)
        {
            if (!isRight)
            {
                problems.Add(message);
            }
        }
    }
}
