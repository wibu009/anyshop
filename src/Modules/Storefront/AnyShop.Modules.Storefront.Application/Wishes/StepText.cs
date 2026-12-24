using System.Text.Json;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;

namespace AnyShop.Modules.Storefront.Application.Wishes;

/// <summary>Says in words what an edit changes: <c>blocks/2/title</c> is the title of block 3.</summary>
internal static class StepText
{
    private const int MostParts = 4;

    public static string Of(IReadOnlyList<ItemEdit> edits)
    {
        var parts = edits.GroupBy(e => Item(e.Section, e.Key)).Select(item =>
        {
            var details = item.Select(e => Detail(e.Path, e.Value is null or { ValueKind: JsonValueKind.Null })).Distinct().ToList();
            var shown = string.Join(", ", details.Take(MostParts).Where(d => d.Length > 0)) + (details.Count > MostParts ? $" and {details.Count - MostParts} more" : "");
            return shown.Length == 0 ? item.Key : $"{item.Key} ({shown})";
        });
        return $"Changed {string.Join("; ", parts)}";
    }

    private static string Item(string? section, string? key) => section switch
    {
        ThemeSection.SectionName => "the look",
        PagesSection.SectionName => $"the page “{key}”",
        EventsSection.SectionName => $"the event “{key}”",
        _ => $"{section} “{key}”",
    };

    private static string Detail(string? path, bool isRemoved)
    {
        var parts = (path ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries);
        var name = parts switch
        {
            [] => "",
            ["blocks", ['-' or '+', ..], ..] => "a new block",
            ["blocks", var number, .. var rest] when int.TryParse(number, out var index) => rest is [var field, ..] ? $"{field} of block {index + 1}" : $"block {index + 1}",
            [var field, ..] => field,
        };
        return isRemoved ? $"without {(name.Length == 0 ? "it" : name)}" : name;
    }
}
