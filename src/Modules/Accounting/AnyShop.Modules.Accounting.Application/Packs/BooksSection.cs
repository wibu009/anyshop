using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Accounting.Application.Packs;

/// <summary>Sets of books that a shop makes itself, usually as a copy of a ready one with other rates or columns.</summary>
internal sealed class BooksSection : IConfigurationSection
{
    public const string SectionName = "books";

    public string Name => SectionName;

    public string Description => "The shop's own sets of books for its accountant: sheets with columns, and figures such as a tax with its rate. A ready set with the same key is replaced. "
        + $"A figure begins with a sum ({string.Join(", ", BookSums.Names)}) or adds earlier figures, and can take a percentage of it. Nobody verifies these forms, so an accountant has to check them.";

    public JsonObject ItemSchema
    {
        get
        {
            JsonObject Text(string description) => new() { ["type"] = "string", ["description"] = description };
            JsonObject Number(string description) => new() { ["type"] = "number", ["description"] = description };
            JsonObject Texts(string description) => new() { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = description };
            JsonObject One<T>() where T : struct, Enum => new() { ["type"] = "string", ["enum"] = new JsonArray([.. Enum.GetNames<T>().Select(n => JsonValue.Create(char.ToLowerInvariant(n[0]) + n[1..]))]) };
            JsonObject Object(JsonArray required, JsonObject properties) => new() { ["type"] = "object", ["required"] = required, ["additionalProperties"] = false, ["properties"] = properties };
            return Object(new JsonArray("name", "period", "sheets", "figures"), new JsonObject
            {
                ["name"] = Text("For example the country and the form."), ["country"] = Text("Two letters."), ["period"] = Text("month, quarter or year"), ["about"] = Text("For whom it is."),
                ["notice"] = Text("In the language of the reader: nobody has verified this form."), ["sources"] = Texts("Where the form and the rates come from."),
                ["sheets"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = Object(new JsonArray("title", "book", "by", "columns"), new JsonObject
                    {
                        ["title"] = Text(""), ["book"] = One<Contracts.Book>(), ["by"] = One<RowBy>(), ["accounts"] = Texts("Cash, Bank, Carrier or Gateway"), ["kinds"] = Texts("Such as Sale, Return, Delivery or Rent"),
                        ["opening"] = new JsonObject { ["type"] = "boolean" },
                        ["columns"] = new JsonObject { ["type"] = "array", ["items"] = Object(new JsonArray("title", "value"), new JsonObject { ["title"] = Text(""), ["value"] = One<ColumnValue>() }) },
                    }),
                },
                ["figures"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = Object(new JsonArray("key", "title"), new JsonObject
                    {
                        ["key"] = Text(""), ["title"] = Text(""), ["sum"] = Text(string.Join(", ", BookSums.Names)), ["add"] = Texts("Keys of earlier figures"), ["subtract"] = Texts("Keys of earlier figures"),
                        ["taxRate"] = Number("Only lines with this rate"), ["kinds"] = Texts("Only these kinds of lines"), ["above"] = Number("Only what goes over this amount since the beginning of the year"),
                        ["percent"] = Number("Only this part of it"), ["notNegative"] = new JsonObject { ["type"] = "boolean" }, ["note"] = Text("What somebody has to check"),
                    }),
                },
            });
        }
    }

    public Task<IReadOnlyDictionary<string, JsonObject>> ExportAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, JsonObject>>(ReadOnlyDictionary<string, JsonObject>.Empty);

    public Task LockAsync(IReadOnlyCollection<string> changedKeys, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        foreach (var (key, item) in items)
        {
            var wrong = new List<string>();
            PackFile.Read(item, wrong);
            problems.AddRange(wrong.Select(message => new ConfigurationProblem(Name, key, "", message)));
        }

        return Task.FromResult<IReadOnlyList<ConfigurationProblem>>(problems);
    }

    public Task<ItemDescription> DescribeAsync(string key, JsonObject? before, JsonObject? after, bool isPending, CancellationToken ct)
    {
        var (old, current) = (before is null ? null : PackFile.Read(before, []), after is null ? null : PackFile.Read(after, []));
        if ((old is null) != (before is null) || (current is null) != (after is null))
        {
            return Task.FromResult(new ItemDescription($"Books \"{key}\"", [], []));
        }

        var (was, will) = (Lines(old), Lines(current));
        return Task.FromResult(new ItemDescription($"Books \"{(current ?? old)!.Name}\"",
            [.. was.Keys.Union(will.Keys).Where(l => was.GetValueOrDefault(l) != will.GetValueOrDefault(l)).Select(l => new DescriptionLine(l, was.GetValueOrDefault(l), will.GetValueOrDefault(l)))],
            current is null ? [] : ["Nobody has verified this form. Let your accountant check it."]));

        static Dictionary<string, string> Lines(BookPack? pack)
        {
            var lines = new Dictionary<string, string>();
            if (pack is null)
            {
                return lines;
            }

            (lines["Name"], lines["Period"]) = (pack.Name, pack.Period);
            foreach (var (i, sheet) in pack.Sheets.Index())
            {
                lines[$"Sheet {i + 1}"] = $"{sheet.Title}: {string.Join(", ", sheet.Columns.Select(c => c.Title))}";
            }

            foreach (var figure in pack.Figures)
            {
                lines[$"Figure {figure.Title}"] = string.Join(", ", new[]
                {
                    figure.Percent is { } percent ? $"{percent}% of" : "", figure.Sum ?? "", figure.Add is { } add ? $"plus {string.Join(", ", add)}" : "",
                    figure.Subtract is { } less ? $"minus {string.Join(", ", less)}" : "", figure.Above is { } above ? $"above {above} in a year" : "", figure.TaxRate is { } rate ? $"at {rate}% tax" : "",
                }.Where(t => t.Length > 0));
            }

            return lines;
        }
    }

    public Task<IReadOnlyList<RetiredKey>> GetRetiredKeysAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetiredKey>>([]);

    /// <summary>Nothing to copy: they are read from the published version.</summary>
    public Task ApplyAsync(IReadOnlyDictionary<string, JsonObject> items, CancellationToken ct) => Task.CompletedTask;
}
