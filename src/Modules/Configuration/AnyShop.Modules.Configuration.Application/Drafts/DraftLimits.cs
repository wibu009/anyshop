using AnyShop.Common.Domain;

namespace AnyShop.Modules.Configuration.Application.Drafts;

/// <summary>Checked before anything else reads the draft, and before it takes the configuration lock.</summary>
internal static class DraftLimits
{
    public const int MaxChanges = 100;

    /// <summary>One AI assistant cannot bury the owner's own drafts.</summary>
    public const int MaxOpenDraftsPerAi = 20;

    private const int MaxJsonLength = 200_000;

    public static void Check(IReadOnlyCollection<ChangeInput?>? changes, InputChecks checks)
    {
        if (changes is null)
        {
            return;
        }

        if (changes.Count > MaxChanges)
        {
            checks.Fail("changes", $"A draft can have at most {MaxChanges} changes.");
        }
        else if (changes.Sum(c => c?.Value?.GetRawText().Length ?? 0) > MaxJsonLength)
        {
            checks.Fail("changes", "The draft is too large.");
        }
    }
}
