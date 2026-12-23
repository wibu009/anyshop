using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AnyShop.Modules.Configuration.Application.Presets;

/// <summary>
/// Every JSON file in this folder is a preset, so a new kind of shop needs no code. A preset only ever becomes a
/// draft: a person still looks at it, approves it and publishes it.
/// </summary>
internal sealed class PresetLibrary
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, Converters = { new JsonStringEnumConverter() } };

    public IReadOnlyList<Preset> Presets { get; } = Load();

    private static List<Preset> Load()
    {
        var assembly = typeof(PresetLibrary).Assembly;
        return
        [
            .. assembly.GetManifestResourceNames().Where(name => name.EndsWith(".preset.json", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal).Select(name =>
                {
                    using var stream = assembly.GetManifestResourceStream(name)!;
                    return JsonSerializer.Deserialize<Preset>(stream, Json)!;
                }),
        ];
    }
}
