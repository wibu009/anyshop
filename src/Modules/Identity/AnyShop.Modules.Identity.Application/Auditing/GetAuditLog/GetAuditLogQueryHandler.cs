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

        if (query.Account is { } account)
        {
            entries = entries.Where(e => e.Actor.Id == account);
        }

        var page = await entries.OrderByDescending(e => e.Id).Take(PageSize)
            .Select(e => new
            {
                e.Id, e.CreatedAt, e.Actor, e.Action, e.SubjectType, e.SubjectId, e.Summary, HasValues = e.Before != null || e.After != null,
            })
            .ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(e => e.Actor), ct);
        return page.ConvertAll(e => new AuditEntryResponse(e.Id, e.CreatedAt, names[e.Actor], e.Action, e.SubjectType, e.SubjectId,
            e.Summary, e.HasValues));
    }
}
