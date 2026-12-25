using System.Reflection;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online.Places;

/// <summary>The provinces of the country and their wards. Carriers only find an address whose names are exactly right.</summary>
[Public]
public sealed record GetPlacesQuery : IQuery<IReadOnlyDictionary<string, IReadOnlyList<string>>>;

internal sealed class GetPlacesQueryHandler : IQueryHandler<GetPlacesQuery, IReadOnlyDictionary<string, IReadOnlyList<string>>>
{
    public Task<Result<IReadOnlyDictionary<string, IReadOnlyList<string>>>> HandleAsync(GetPlacesQuery query, CancellationToken ct) =>
        Task.FromResult(Result.From(PlaceList.All));
}

/// <summary>The names for the classes that talk to a carrier.</summary>
public static class PlaceNames
{
    public static IEnumerable<string> Provinces => PlaceList.All.Keys;

    public static IEnumerable<string> WardsOf(string province) => PlaceList.All.TryGetValue(province, out var wards) ? wards : [];
}

/// <summary>
/// The 34 provinces and 3321 wards of Vietnam since July 2025, when the districts were abolished. The largest two cities come
/// first. When another country gets a carrier, it needs a list of its own.
/// </summary>
internal static class PlaceList
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } = Load();

    public static bool Has(string province, string ward) => All.TryGetValue(province, out var wards) && wards.Contains(ward);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Load()
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("AnyShop.Modules.Orders.Application.Online.Places.vn.places.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, IReadOnlyList<string>>>(file)!;
    }
}
