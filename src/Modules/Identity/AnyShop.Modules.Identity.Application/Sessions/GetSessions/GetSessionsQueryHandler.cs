using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Sessions.GetSessions;

internal sealed class GetSessionsQueryHandler(IReadDb db, ICurrentAccess currentAccess, TimeProvider clock)
    : IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionResponse>>
{
    public async Task<Result<IReadOnlyList<SessionResponse>>> HandleAsync(GetSessionsQuery query, CancellationToken ct)
    {
        var (access, now) = (currentAccess.Get(), clock.GetUtcNow());
        var (used, begun) = (now - Session.Idle, now - Session.Longest);
        return await db.Query<Session>()
            .Where(s => s.UserId == access.Actor.Id && s.Version == access.SessionVersion && s.EndedAt == null && s.LastUsedAt > used && s.CreatedAt > begun)
            .OrderByDescending(s => s.Id == access.SessionId).ThenByDescending(s => s.LastUsedAt).Take(100)
            .Select(s => new SessionResponse(s.Id, s.Device, s.Address, s.CreatedAt, s.LastUsedAt, s.Id == access.SessionId)).ToListAsync(ct);
    }
}
