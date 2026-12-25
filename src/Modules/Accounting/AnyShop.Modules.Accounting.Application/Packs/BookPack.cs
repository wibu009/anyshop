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
/// <param name="Words">Kinds and descriptions in the language of the form, by their English text.</param>
public sealed record BookPack(
    string Name, string Period, IReadOnlyList<SheetDefinition> Sheets, IReadOnlyList<FigureDefinition> Figures, string? Country = null, string? About = null, string? Notice = null, IReadOnlyList<string>? Sources = null,
    IReadOnlyDictionary<string, string>? Words = null)
{
    /// <summary>The descriptions of AnyShop are English. {0} stands for any text, such as a number.</summary>
    public string? Say(string? text)
    {
        if (text is null || Words is null)
        {
            return text;
        }

        if (Words.TryGetValue(text, out var word))
        {
            return word;
        }

        foreach (var (from, to) in Words)
        {
            var hole = from.IndexOf("{0}", StringComparison.Ordinal);
            if (hole >= 0 && text.Length > from.Length - 3 && text.StartsWith(from[..hole], StringComparison.Ordinal) && text.EndsWith(from[(hole + 3)..], StringComparison.Ordinal))
            {
                return to.Replace("{0}", text[hole..^(from.Length - hole - 3)], StringComparison.Ordinal);
            }
        }

        return text;
    }
}

/// <param name="Book">Which lines it shows.</param>
/// <param name="By">One row for each line, or added up by day, month, taxRate, kind, account or product.</param>
/// <param name="Accounts">Only these accounts of money.</param>
/// <param name="Kinds">Only these kinds of lines.</param>
/// <param name="Opening">Begin with what was there before.</param>
/// <param name="Note">What is missing in it, or what somebody has to check.</param>
public sealed record SheetDefinition(
    string Title, Book Book, RowBy By, IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<string>? Accounts = null, IReadOnlyList<string>? Kinds = null, bool Opening = false, string? Note = null);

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
    Unit,
    Net,
    TaxRate,
    Tax,
    Gross,
    Cost,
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
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>What a column can show in each book. Everywhere else it would only be empty or zero.</summary>
    private static readonly IReadOnlyDictionary<ColumnValue, Book[]> Special = new Dictionary<ColumnValue, Book[]>
    {
        [ColumnValue.Net] = [Book.Sales, Book.Purchases, Book.Expenses], [ColumnValue.Gross] = [Book.Sales, Book.Purchases, Book.Expenses], [ColumnValue.Tax] = [Book.Sales, Book.Expenses],
        [ColumnValue.TaxRate] = [Book.Sales, Book.Expenses], [ColumnValue.Cost] = [Book.Sales], [ColumnValue.In] = [Book.Money, Book.Goods], [ColumnValue.Out] = [Book.Money, Book.Goods],
        [ColumnValue.Balance] = [Book.Money, Book.Goods], [ColumnValue.QuantityIn] = [Book.Goods], [ColumnValue.QuantityOut] = [Book.Goods], [ColumnValue.QuantityBalance] = [Book.Goods],
        [ColumnValue.Product] = [Book.Goods], [ColumnValue.Sku] = [Book.Goods], [ColumnValue.Unit] = [Book.Goods], [ColumnValue.Account] = [Book.Money],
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
        if (pack.Sheets.Contains(null!) || pack.Figures.Contains(null!) || pack.Sheets.Any(s => s.Columns.Contains(null!)))
        {
            problems.Add("There is an empty item in a list of sheets, columns or figures.");
            return null;
        }

        Check(pack.Country is null or { Length: 2 }, "The country has two letters.");
        Check(pack.About is null or { Length: <= 2000 } && pack.Notice is null or { Length: <= 1000 }, "The description can have at most 2,000 characters, and the notice 1,000.");
        Check(pack.Words is null || (pack.Words.Count <= 200 && pack.Words.All(w => w.Key.Length is > 0 and <= 200 && w.Value is { Length: <= 200 })), "There can be at most 200 words with 200 characters.");
        Check(pack.Sources is null || (pack.Sources.Count <= 20 && pack.Sources.All(s => s is { Length: <= 500 })), "There can be at most 20 sources with 500 characters.");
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
            Check(sheet.Accounts is null || sheet.Accounts.All(MoneyAccounts.All.Contains), $"The accounts of \"{sheet.Title}\" can be {string.Join(", ", MoneyAccounts.All)}.");
            CheckKinds(sheet.Title, sheet.Kinds, sheet.Book);
            Check(sheet.Note is null or { Length: <= 500 }, $"The note of \"{sheet.Title}\" can have at most 500 characters.");
            Check(sheet.By switch { RowBy.Account => sheet.Book == Book.Money, RowBy.Product => sheet.Book == Book.Goods, RowBy.TaxRate => sheet.Book is Book.Sales or Book.Expenses, _ => true },
                $"The sheet \"{sheet.Title}\" cannot have one row for each {JsonNamingPolicy.CamelCase.ConvertName(sheet.By.ToString())}, because its book has none.");
            foreach (var column in (sheet.Columns ?? []).Where(c => Special.TryGetValue(c.Value, out var those) && !those.Contains(sheet.Book)))
            {
                Check(false, $"The sheet \"{sheet.Title}\" cannot show \"{JsonNamingPolicy.CamelCase.ConvertName(column.Value.ToString())}\", because its book has none.");
            }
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
            Check(figure.Sum is not null || (figure.TaxRate is null && figure.Kinds is null), $"\"{figure.Title}\" can only choose a tax rate or kinds if it begins with a sum.");
            Check(figure.Note is null or { Length: <= 500 }, $"The note of \"{figure.Title}\" can have at most 500 characters.");
            if (figure.Sum is not null && BookSums.Names.Contains(figure.Sum))
            {
                var book = BookSums.BookOf(figure.Sum);
                CheckKinds(figure.Title, figure.Kinds, book);
                Check(figure.TaxRate is null || book is Book.Sales or Book.Expenses, $"\"{figure.Title}\" cannot choose a tax rate, because its sum has none.");
            }

            known.Add(figure.Key ?? "");
        }

        return problems.Count > before ? null : pack;

        void CheckKinds(string? title, IReadOnlyList<string>? kinds, Book book) =>
            Check(kinds is null || kinds.All(BookKinds.All[book].Contains), $"The kinds of \"{title}\" can be {string.Join(", ", BookKinds.All[book])}.");

        void Check(bool isRight, string message)
        {
            if (!isRight)
            {
                problems.Add(message);
            }
        }
    }
}
