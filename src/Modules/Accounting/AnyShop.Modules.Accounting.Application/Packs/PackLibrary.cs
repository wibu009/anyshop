using System.Reflection;
using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Accounting.Application.Packs;

/// <summary>The sets of books that come with AnyShop, and those that the shop made itself in the section <c>books</c>.</summary>
internal sealed class PackLibrary(IConfigurationReader configuration)
{
    private const string Ending = ".books.json";
    private static readonly Lazy<IReadOnlyList<KnownPack>> Ready = new(Load);

    /// <summary>With their keys. Own ones win over ready ones with the same key, so a shop can correct a form.</summary>
    public async Task<IReadOnlyList<KnownPack>> GetAsync(CancellationToken ct)
    {
        var own = (await configuration.GetItemsAsync(BooksSection.SectionName, ct)).Select(i => (i.Key, i.Value, Pack: PackFile.Read(i.Value, []))).Where(i => i.Pack is not null)
            .Select(i => new KnownPack(i.Key, i.Pack!, i.Value, IsOwn: true)).ToList();
        return [.. own.OrderBy(p => p.Pack.Name, StringComparer.Ordinal), .. Ready.Value.Where(r => own.TrueForAll(o => o.Key != r.Key))];
    }

    private static IReadOnlyList<KnownPack> Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return [.. assembly.GetManifestResourceNames().Where(n => n.EndsWith(Ending, StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(name =>
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var (item, problems) = (JsonNode.Parse(stream)!.AsObject(), new List<string>());
            return new KnownPack(name[..^Ending.Length].Split('.')[^1], PackFile.Read(item, problems) ?? throw new InvalidOperationException($"{name}: {string.Join(" ", problems)}"), item, IsOwn: false);
        })];
    }
}

/// <param name="Written">The same as it is written, to copy and change it.</param>
/// <param name="IsOwn">The shop made or changed it.</param>
public sealed record KnownPack(string Key, BookPack Pack, JsonObject Written, bool IsOwn);
