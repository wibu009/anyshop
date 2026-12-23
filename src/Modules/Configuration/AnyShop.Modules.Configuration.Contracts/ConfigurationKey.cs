using System.Text.RegularExpressions;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>The stable name of a configuration item. It never changes, even if the display name does.</summary>
public static partial class ConfigurationKey
{
    public const string Requirement = "A key has 1 to 50 characters: small letters a-z, digits and hyphens, starting with a letter or digit.";

    public static bool IsValid(string? key) => key is not null && Pattern().IsMatch(key);

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]{0,49}\z")]
    private static partial Regex Pattern();
}
