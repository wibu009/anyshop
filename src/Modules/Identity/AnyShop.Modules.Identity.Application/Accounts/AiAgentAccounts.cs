namespace AnyShop.Modules.Identity.Application.Accounts;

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
