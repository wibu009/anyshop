namespace AnyShop.Modules.Identity.Application.Accounts;

/// <summary>A class and not a record, so its text form can never reveal the password.</summary>
public sealed class IdentitySettings
{
    /// <summary>Whether the AI accounts exist and can sign in.</summary>
    public required bool AiAgentAccounts { get; init; }

    /// <summary>The owner to create on the first run.</summary>
    public string? OwnerEmail { get; init; }

    /// <summary>Comes from local settings, never from the repository.</summary>
    public string? OwnerPassword { get; init; }

    /// <summary>Sample accounts have a public password, so they work only while the setting is on.</summary>
    public bool Allows(bool isSample) => !isSample || AiAgentAccounts;
}
