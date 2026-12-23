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
    private readonly Dictionary<string, IConfigurationSection> _sections = sections.ToDictionary(s => s.Name);

    public IEnumerable<IConfigurationSection> Sections => _sections.Values.OrderBy(s => s.Name, StringComparer.Ordinal);

    /// <summary>
    /// Checks only the shape of a draft. A draft may still have mistakes in its content; they block the approval.
    /// </summary>
    public Result<IReadOnlyList<ConfigurationChange>> ReadChanges(IReadOnlyList<ChangeInput>? inputs, InputChecks checks)
    {
        var changes = checks.Items(inputs, "changes");
        checks.That(changes.DistinctBy(c => (c.Section, c.Key)).Count() == changes.Count, "changes", "An item appears twice.");
        var result = new List<ConfigurationChange>();
        foreach (var (index, change) in changes.Index())
        {
            checks.That(change.Section is not null && _sections.ContainsKey(change.Section), $"changes.{index}.section",
                $"The section must be one of: {string.Join(", ", Sections.Select(s => s.Name))}.");
            checks.That(ConfigurationKey.IsValid(change.Key), $"changes.{index}.key", ConfigurationKey.Requirement);
            JsonObject? value = null;
            checks.That(change.Value is null or { ValueKind: JsonValueKind.Null } || DraftValue.TryRead(change.Value.Value, out value),
                $"changes.{index}.value", "The value must be a plain JSON object, or null to remove the item. It cannot repeat a field, nest deeply or hold huge numbers.");
            result.Add(new ConfigurationChange(change.Section ?? "", change.Key ?? "", value));
        }

        return checks.Error is { } error ? error : Result.From<IReadOnlyList<ConfigurationChange>>(result);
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

    /// <summary>What a person has to know about every changed item.</summary>
    /// <param name="isPending">Whether the change can still happen, or is history.</param>
    public async Task<IReadOnlyList<DifferenceResponse>> DescribeAsync(
        ConfigurationSnapshot before, ConfigurationSnapshot after, bool isPending, CancellationToken ct)
    {
        var differences = new List<DifferenceResponse>();
        foreach (var d in before.DifferencesTo(after))
        {
            var description = _sections.TryGetValue(d.Section, out var section)
                ? await section.DescribeAsync(d.Key, d.Before, d.After, isPending, ct)
                : new ItemDescription($"{d.Section} {d.Key}", [], []);
            differences.Add(new DifferenceResponse(d.Section, d.Key, d.Kind.ToString(), description.Title, description.Lines,
                description.Warnings, d.Before, d.After));
        }

        return differences;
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
