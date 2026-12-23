using System.Text.Json.Nodes;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;

internal sealed class GetAuditLogQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetAuditLogQuery, IReadOnlyList<AuditEntryResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<AuditEntryResponse>>> HandleAsync(GetAuditLogQuery query, CancellationToken ct)
    {
        var entries = db.Query<AuditEntry>();
        if (query.Before is { } before)
        {
            entries = entries.Where(e => e.Id < before);
        }

        var page = await entries.OrderByDescending(e => e.Id).Take(PageSize).ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(e => e.Actor), ct);
        return page.ConvertAll(e => new AuditEntryResponse(e.Id, e.CreatedAt, names[e.Actor], e.Action, e.SubjectType, e.SubjectId,
            e.Summary, Parse(e.Before), Parse(e.After)));
    }

    private static JsonNode? Parse(string? json) => json is null ? null : JsonNode.Parse(json);
}
