using System.Text.Encodings.Web;
using System.Text.Json;
using AnyShop.Common.Domain;
using AnyShop.Modules.Configuration.Domain;

namespace AnyShop.Modules.Configuration.Application.Drafts;

/// <summary>Checked before anything else reads the draft, and before it takes the configuration lock.</summary>
internal static class DraftLimits
{
    public const int MaxChanges = 100;

    /// <summary>One AI assistant cannot bury the owner's own drafts.</summary>
    public const int MaxOpenDraftsPerAi = 20;

    private const int MaxJsonLength = 200_000;

    /// <summary>Counts a letter such as "ế" as one, like the text that a person sends.</summary>
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The same for a draft that was put together from small steps.</summary>
    public static void Check(IReadOnlyCollection<ConfigurationChange> changes, InputChecks checks)
    {
        checks.That(changes.Count <= MaxChanges, "edits", $"A draft can have at most {MaxChanges} changes.");
        checks.That(changes.All(c => DraftValue.IsGood(c.Value)), "edits", DraftValue.Requirement);
        checks.That(changes.Sum(c => c.Value is null ? 0 : JsonSerializer.Serialize(c.Value, Plain).Length) <= MaxJsonLength, "edits", "The draft is too large.");
    }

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
