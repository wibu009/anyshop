namespace AnyShop.Modules.Configuration.Contracts;

/// <param name="Field">The field inside the item, or empty if the item as a whole is wrong.</param>
public sealed record ConfigurationProblem(string Section, string Key, string Field, string Message);
