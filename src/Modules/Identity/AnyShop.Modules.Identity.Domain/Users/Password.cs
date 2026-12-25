using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Domain.Users;

public static class Password
{
    public const int MinLength = 10;

    /// <summary>Longer than anyone types, and short enough that hashing it costs nothing special.</summary>
    private const int MaxLength = 200;

    /// <summary>A shorter part of a name is in too many good passwords by chance.</summary>
    private const int ShortestName = 4;

    /// <param name="email">Of the account. A password that contains it, or the name, is easy to guess.</param>
    public static void Check(InputChecks checks, string? password, string field, string? email, string? name)
    {
        if (password?.Length is not (>= MinLength and <= MaxLength))
        {
            checks.That(false, field, $"A password needs {MinLength} to {MaxLength} characters.");
            return;
        }

        var parts = $"{email?.Split('@')[0]} {name}".Split([' ', '.', '-', '_', '+'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(part => part.Length >= ShortestName && password.Contains(part, StringComparison.OrdinalIgnoreCase)))
        {
            checks.That(false, field, "Do not use the name or the email address in the password. Others try these first.");
            return;
        }

        checks.That(!CommonPasswords.Contains(password), field,
            "Many people use this password, so others try it first. Take for example four words that have nothing to do with each other.");
    }
}
