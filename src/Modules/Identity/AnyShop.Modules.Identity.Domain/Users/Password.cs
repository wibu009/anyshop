using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Domain.Users;

public static class Password
{
    public const int MinLength = 10;

    /// <summary>Longer than anyone types, and short enough that hashing it costs nothing special.</summary>
    private const int MaxLength = 200;

    public static void Check(InputChecks checks, string? password, string field) =>
        checks.That(password?.Length is >= MinLength and <= MaxLength, field, $"A password needs {MinLength} to {MaxLength} characters.");
}
