using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;

public sealed record GetConfigurationQuery : IQuery<ConfigurationResponse>;

/// <summary>The published configuration.</summary>
public sealed record ConfigurationResponse(int Version, JsonObject Sections, IReadOnlyList<FeatureResponse> Features, IReadOnlyList<RetiredKeyResponse> RetiredKeys);

/// <summary>A key that was used before. Using it again brings the old item back, together with its records.</summary>
public sealed record RetiredKeyResponse(string Section, string Key, string Name);

public sealed record FeatureResponse(string Key, string Name, string Description, bool IsEnabled);
