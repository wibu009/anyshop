using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Auditing;

/// <summary>Carries the audit log to a storage outside, one part after another and always in order.</summary>
internal sealed class AuditCopier(
    IReadDb db, IAuditCopyRepository copies, IAuditStorage storage, SecurityMessages messages, IUnitOfWork unitOfWork, TimeProvider clock)
{
    private const int MostEntries = 500;

    /// <summary>An entry gets its number before its transaction ends. So a lower number can show up a moment after a higher one.</summary>
    private static readonly TimeSpan UntilComplete = TimeSpan.FromMinutes(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>True if there may be more to send at once.</returns>
    public async Task<bool> SendNextAsync(CancellationToken ct)
    {
        if (storage.Host is null)
        {
            return false;
        }

        var last = await db.Query<AuditCopy>().Select(c => (long?)c.LastEntryId).SingleOrDefaultAsync(ct) ?? 0;
        var until = clock.GetUtcNow() - UntilComplete;
        var entries = await db.Query<AuditEntry>().Where(e => e.Id > last && e.CreatedAt <= until).OrderBy(e => e.Id).Take(MostEntries).ToListAsync(ct);
        if (entries.Count == 0)
        {
            return false;
        }

        var lines = new StringBuilder();
        foreach (var e in entries)
        {
            lines.Append(JsonSerializer.Serialize(new
            {
                e.Id, e.CreatedAt, ActorType = e.Actor.Type.ToString(), ActorId = e.Actor.Id, e.Actor.OnBehalfOfId, e.Action, e.SubjectType, e.SubjectId, e.Summary,
                Before = Parse(e.Before), After = Parse(e.After),
            }, Json)).Append('\n');
        }

        var hasArrived = await storage.SendAsync(lines.ToString(), ct);
        await unitOfWork.InTransactionAsync<bool>("audit-copy", async () =>
        {
            var copy = await copies.GetAsync(ct);
            if (copy.LastEntryId != last)
            {
                // Another server sent the same part.
                return true;
            }

            if (hasArrived)
            {
                copy.Reach(entries[^1].Id, clock.GetUtcNow());
            }
            else if (copy.Fail(clock.GetUtcNow()))
            {
                await messages.TellOwnerAsync("The audit log does not reach its storage",
                    $"For more than an hour, {storage.Host} has not taken new entries of the audit log. They are safe in the shop and go out when it works again. "
                    + "Somebody who broke in could also have stopped it, so please look at it.", ct);
            }

            return true;
        }, ct);
        return hasArrived && entries.Count == MostEntries;
    }

    private static JsonNode? Parse(string? json) => json is null ? null : JsonNode.Parse(json);
}
