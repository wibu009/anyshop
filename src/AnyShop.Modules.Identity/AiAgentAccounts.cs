namespace AnyShop.Modules.Identity;

/// <summary>
/// Accounts for AI agents in local development. The password is public on purpose: it is in the repository.
/// See .claude/rules/ai-agent-accounts.md.
/// </summary>
public static class AiAgentAccounts
{
    public const string Setting = "SampleData:AiAgentAccounts";
    public const string LocationName = "AI Sandbox";
    public const string OwnerEmail = "ai.owner@anyshop.local";
    public const string OwnerPassword = "local-ai-agent-only";

    internal static bool IsReserved(string email) =>
        email.StartsWith("ai.", StringComparison.Ordinal) && email.EndsWith("@anyshop.local", StringComparison.Ordinal);
}

/// <summary>A class and not a record, so its text form can never reveal the password.</summary>
public sealed class IdentitySettings
{
    /// <summary>Whether the AI accounts exist and can sign in.</summary>
    public required bool AiAgentAccounts { get; init; }

    /// <summary>The owner to create on the first run.</summary>
    public string? OwnerEmail { get; init; }

    /// <summary>Comes from local settings, never from the repository.</summary>
    public string? OwnerPassword { get; init; }
}
