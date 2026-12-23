namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>A feature the owner can turn on or off. The module that has the feature registers it.</summary>
public sealed record FeatureDefinition(string Key, string Name, string Description, bool EnabledByDefault);
