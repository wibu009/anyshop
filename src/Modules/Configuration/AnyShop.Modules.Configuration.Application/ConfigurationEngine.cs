using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Application.Drafts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>Runs a configuration through the sections that the modules registered.</summary>
internal sealed class ConfigurationEngine(IEnumerable<IConfigurationSection> sections)
{
    private const int MaxChanges = 100;
    private const int MaxJsonLength = 200_000;

    private readonly Dictionary<string, IConfigurationSection> _sections = sections.ToDictionary(s => s.Name);

    public IEnumerable<IConfigurationSection> Sections => _sections.Values.OrderBy(s => s.Name, StringComparer.Ordinal);

    /// <summary>
    /// Checks only the shape of a draft. A draft may still have mistakes in its content; they block the approval.
    /// </summary>
    public Result<IReadOnlyList<ConfigurationChange>> ReadChanges(IReadOnlyList<ChangeInput>? inputs, InputChecks checks)
    {
        var changes = checks.Items(inputs, "changes");
        checks.That(changes.Count <= MaxChanges, "changes", $"A draft can have at most {MaxChanges} changes.");
        checks.That(changes.DistinctBy(c => (c.Section, c.Key)).Count() == changes.Count, "changes", "An item appears twice.");
        foreach (var (index, change) in changes.Index())
        {
            checks.That(change.Section is not null && _sections.ContainsKey(change.Section), $"changes.{index}.section",
                $"The section must be one of: {string.Join(", ", Sections.Select(s => s.Name))}.");
            checks.That(ConfigurationKey.IsValid(change.Key), $"changes.{index}.key", ConfigurationKey.Requirement);
            checks.That(change.Value is null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null }, $"changes.{index}.value",
                "The value must be a JSON object, or null to remove the item.");
        }

        checks.That(changes.Sum(c => c.Value?.GetRawText().Length ?? 0) <= MaxJsonLength, "changes", "The draft is too large.");
        checks.That(changes.All(c => c.Value?.GetRawText().Contains("\\u0000", StringComparison.Ordinal) != true), "changes",
            "Text cannot contain a NUL character.");
        return checks.Error is { } error
            ? error
            : Result.From<IReadOnlyList<ConfigurationChange>>([.. changes.Select(c =>
                new ConfigurationChange(c.Section!, c.Key!, c.Value is { ValueKind: JsonValueKind.Object } value ? JsonObject.Create(value) : null))]);
    }

    public async Task<IReadOnlyList<ConfigurationProblem>> ValidateAsync(ConfigurationSnapshot candidate, CancellationToken ct)
    {
        var problems = new List<ConfigurationProblem>();
        foreach (var section in Sections)
        {
            problems.AddRange(await section.ValidateAsync(candidate.Items(section.Name), ct));
        }

        return problems;
    }

    /// <summary>Checks the candidate against the latest records and puts it into use. Must run in the publishing transaction.</summary>
    public async Task<Result> PutIntoUseAsync(ConfigurationSnapshot current, ConfigurationSnapshot candidate, CancellationToken ct)
    {
        var differences = current.DifferencesTo(candidate);
        if (differences.Count == 0)
        {
            return ConfigurationErrors.NothingToPublish;
        }

        foreach (var section in Sections)
        {
            await section.LockAsync([.. differences.Where(d => d.Section == section.Name).Select(d => d.Key)], ct);
        }

        var problems = await ValidateAsync(candidate, ct);
        if (problems.Count > 0)
        {
            return ConfigurationErrors.Invalid(problems.Select(p => p.Message).Distinct());
        }

        foreach (var section in Sections)
        {
            await section.ApplyAsync(candidate.Items(section.Name), ct);
        }

        return Result.Success;
    }
}
