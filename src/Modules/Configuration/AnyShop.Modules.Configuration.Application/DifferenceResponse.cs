using System.Text.Json.Nodes;
using AnyShop.Modules.Configuration.Domain;

namespace AnyShop.Modules.Configuration.Application;

public sealed record DifferenceResponse(string Section, string Key, string Kind, JsonObject? Before, JsonObject? After)
{
    internal static IReadOnlyList<DifferenceResponse> Between(ConfigurationSnapshot before, ConfigurationSnapshot after) =>
        [.. before.DifferencesTo(after).Select(d => new DifferenceResponse(d.Section, d.Key, d.Kind.ToString(), d.Before, d.After))];
}
