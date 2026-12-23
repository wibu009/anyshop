using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;

public sealed record GetConfigurationQuery : IQuery<ConfigurationResponse>;

/// <summary>The published configuration.</summary>
public sealed record ConfigurationResponse(int Version, JsonObject Sections, IReadOnlyList<FeatureResponse> Features);

public sealed record FeatureResponse(string Key, string Name, string Description, bool IsEnabled);
