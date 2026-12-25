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

    /// <summary>Many web servers take no more than 1 MB unless somebody changes that.</summary>
    private const int MostBytes = 1_000_000;

    /// <summary>A whole draft can be larger. Then its values stay in the shop, and the entry says so.</summary>
    private const int MostBytesOfEntry = 500_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>True if there may be more to do at once.</returns>
    public async Task<bool> SendNextAsync(CancellationToken ct)
    {
        if (storage.Host is null)
        {
            return false;
        }

        var copy = await db.Query<AuditCopy>().SingleOrDefaultAsync(ct);
        if (copy is not { NextEntryId: { } until, NextAfter: { } after } || copy.StorageHash != storage.AddressHash)
        {
            return await PlanAsync(ct);
        }

        if (!await copies.AreOverBeforeAsync(after, ct))
        {
            return false;
        }

        var (lines, last) = await ReadAsync(copy.LastEntryId, until, ct);
        var hasArrived = await storage.SendAsync(lines, ct);
        await ChangeAsync(copy, async now =>
        {
            if (hasArrived)
            {
                now.Reach(last, clock.GetUtcNow());
            }
            else if (now.Fail(clock.GetUtcNow()))
            {
                await messages.TellOwnerAsync("The audit log does not reach its storage",
                    $"For more than an hour, {storage.Host} has not taken new entries of the audit log. They are safe in the shop and go out when it works again. "
                    + "Somebody who broke in could also have stopped it, so please look at it.", ct);
            }
        }, ct);
        return hasArrived;
    }

    /// <summary>Decides how far the next parts go.</summary>
    private async Task<bool> PlanAsync(CancellationToken ct)
    {
        var (newest, transaction) = await copies.LookAsync(ct);
        var hasNew = false;
        await ChangeAsync(before: null, copy =>
        {
            copy.GoTo(storage.AddressHash);
            // Another server may have planned it in this moment.
            hasNew = newest > copy.LastEntryId;
            if (hasNew && copy.NextEntryId is null)
            {
                copy.PlanUntil(newest, transaction);
            }

            return Task.CompletedTask;
        }, ct);
        return hasNew;
    }

    /// <param name="before">Nothing happens if another server has gone on since.</param>
    private Task ChangeAsync(AuditCopy? before, Func<AuditCopy, Task> change, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<bool>("audit-copy", async () =>
        {
            var copy = await copies.GetAsync(ct);
            if (before is null || (copy.LastEntryId == before.LastEntryId && copy.StorageHash == before.StorageHash))
            {
                await change(copy);
            }

            return true;
        }, ct);

    /// <returns>One entry in each line, and the number of the last one.</returns>
    private async Task<(string Lines, long Last)> ReadAsync(long after, long until, CancellationToken ct)
    {
        var (lines, size, last) = (new StringBuilder(), 0, after);
        // One by one, because the values of 500 entries could fill the memory.
        await foreach (var entry in db.Query<AuditEntry>().Where(e => e.Id > after && e.Id <= until).OrderBy(e => e.Id).Take(MostEntries).AsAsyncEnumerable().WithCancellation(ct))
        {
            var line = Write(entry, withValues: true);
            if (Encoding.UTF8.GetByteCount(line) > MostBytesOfEntry)
            {
                line = Write(entry, withValues: false);
            }

            size += Encoding.UTF8.GetByteCount(line);
            if (size > MostBytes)
            {
                break;
            }

            lines.Append(line);
            last = entry.Id;
        }

        return (lines.ToString(), last);
    }

    private static string Write(AuditEntry e, bool withValues) => JsonSerializer.Serialize(new
    {
        e.Id, e.CreatedAt, ActorType = e.Actor.Type.ToString(), ActorId = e.Actor.Id, e.Actor.OnBehalfOfId, e.Action, e.SubjectType, e.SubjectId, e.Summary,
        Before = withValues ? Parse(e.Before) : null, After = withValues ? Parse(e.After) : null, ValuesLeftOut = !withValues,
    }, Json) + "\n";

    private static JsonNode? Parse(string? json) => json is null ? null : JsonNode.Parse(json);
}
