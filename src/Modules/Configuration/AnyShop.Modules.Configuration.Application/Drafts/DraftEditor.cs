using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts;

internal sealed class DraftEditor(
    IDraftRepository drafts, IReadDb db, PublishedConfiguration published, ConfigurationEngine engine, IAuditLog audit, ICurrentActor currentActor, TimeProvider clock)
    : IDraftEditor
{
    private const int MostEdits = 200;

    public async Task<DraftState?> FindAsync(Guid draftId, CancellationToken ct) =>
        await db.Query<Draft>().Where(d => d.Id == draftId).Select(d => new DraftState(d.Id, d.Title, d.Revision, d.Status == DraftStatus.Open)).SingleOrDefaultAsync(ct);

    public async Task<Result<DraftState>> EditAsync(
        Guid draftId, int revision, IReadOnlyList<ItemEdit>? edits, IReadOnlyCollection<string> sections, CancellationToken ct)
    {
        var checks = new InputChecks();
        var steps = checks.Items(edits, "edits");
        checks.That(steps.Count is > 0 and <= MostEdits, "edits", $"Send 1 to {MostEdits} edits at once.");
        if (checks.Error is { } wrong)
        {
            return wrong;
        }

        if (await drafts.FindAsync(draftId, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var allowed = engine.Sections.Select(s => s.Name).Where(name => sections.Count == 0 || sections.Contains(name)).ToList();
        var now = (await published.GetAsync(ct)).With(draft.Changes);
        var changed = new Dictionary<(string Section, string Key), JsonObject?>();
        foreach (var (index, step) in steps.Index())
        {
            var field = $"edits.{index}";
            if (step.Section is null || !allowed.Contains(step.Section))
            {
                return Error.InvalidField($"{field}.section", $"The section must be one of: {string.Join(", ", allowed)}.");
            }

            if (!ConfigurationKey.IsValid(step.Key))
            {
                return Error.InvalidField($"{field}.key", ConfigurationKey.Requirement);
            }

            var isRemoved = step.Value is null or { ValueKind: JsonValueKind.Null };
            JsonNode? value = null;
            if (!isRemoved && !DraftValue.TryCopy(step.Value!.Value, out value))
            {
                return Error.InvalidField($"{field}.value", DraftValue.Requirement);
            }

            var id = (step.Section, step.Key!);
            if (string.IsNullOrEmpty(step.Path))
            {
                if (!isRemoved && value is not JsonObject)
                {
                    return Error.InvalidField($"{field}.value", "A whole item is a JSON object. Set \"path\" to change a part of it.");
                }

                changed[id] = value as JsonObject;
                continue;
            }

            var item = changed.TryGetValue(id, out var earlier) ? earlier : now.Items(step.Section).GetValueOrDefault(step.Key!)?.DeepClone().AsObject();
            if (item is null)
            {
                return Error.InvalidField($"{field}.key", $"There is no \"{step.Key}\" yet. Send the whole item without a path.");
            }

            if (ItemPath.Apply(item, step.Path, value) is { } problem)
            {
                return Error.InvalidField($"{field}.path", problem);
            }

            changed[id] = item;
        }

        var changes = draft.Changes.Where(c => !changed.ContainsKey((c.Section, c.Key)))
            .Concat(changed.Select(c => new ConfigurationChange(c.Key.Section, c.Key.Key, c.Value))).ToList();
        DraftLimits.Check(changes, checks);
        if (checks.Error is { } tooMuch)
        {
            return tooMuch;
        }

        var edited = draft.Edit(revision, draft.Title, changes, currentActor.Get(), clock.GetUtcNow());
        if (!edited.IsSuccess)
        {
            return edited.Error;
        }

        audit.Record(DraftAudit.For(draft, "edited", "Edited") with
        {
            // Only the steps. All of the draft for every small step would fill the log.
            After = new { draft.Revision, edits = steps },
        });
        return new DraftState(draft.Id, draft.Title, draft.Revision, IsOpen: true);
    }
}
