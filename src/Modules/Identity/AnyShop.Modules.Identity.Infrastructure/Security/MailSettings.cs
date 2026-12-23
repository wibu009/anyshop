using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

/// <summary>A class and not a record, so its text form can never reveal the password.</summary>
public sealed class MailSettings
{
    /// <summary>The SMTP server. Without it, messages only show up inside the shop.</summary>
    public string? Host { get; init; }
    public int Port { get; init; } = 587;
    public string? User { get; init; }

    /// <summary>Comes from the environment or local settings, never from the repository.</summary>
    public string? Password { get; init; }

    /// <summary>The address of the sender.</summary>
    public string? From { get; init; }

    /// <summary>Only a test server on the same computer should go without.</summary>
    public bool UseTls { get; init; } = true;
}
