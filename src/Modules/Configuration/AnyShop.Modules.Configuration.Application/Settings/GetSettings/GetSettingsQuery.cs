using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application.Settings.GetSettings;

[SignedIn]
public sealed record GetSettingsQuery : IQuery<IReadOnlyList<SettingResponse>>;

/// <param name="Value">The value in use.</param>
/// <param name="Choices">Only for a setting with a fixed list of values.</param>
public sealed record SettingResponse(
    string Key, string Group, string Name, string Description, string Requirement, JsonNode Value, JsonNode Default,
    IReadOnlyList<string>? Choices);
