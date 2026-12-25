using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.GetAccountWork;

internal sealed class GetAccountWorkQueryHandler(IReadDb db, IEnumerable<IAccountFigures> sources, TimeProvider clock)
    : IQueryHandler<GetAccountWorkQuery, AccountWorkResponse>
{
    private const int MostDays = 180;
    private const int MostSessions = 100;

    public async Task<Result<AccountWorkResponse>> HandleAsync(GetAccountWorkQuery query, CancellationToken ct)
    {
        if (await db.Query<User>().SingleOrDefaultAsync(u => u.Id == query.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        var now = clock.GetUtcNow();
        var since = now.AddDays(-Math.Clamp(query.Days, 1, MostDays));
        var figures = new List<AccountFigure>();
        foreach (var source in sources)
        {
            figures.AddRange(await source.GetAsync(user.Id, since, ct));
        }

        var (used, begun) = (now - Session.Idle, now - Session.Longest);
        var sessions = await db.Query<Session>().Where(s => s.UserId == user.Id && s.LastUsedAt >= since).OrderByDescending(s => s.LastUsedAt).Take(MostSessions)
            .Select(s => new AccountSessionResponse(s.Id, s.Device, s.Address, s.CreatedAt, s.LastUsedAt,
                s.EndedAt == null && s.Version == user.SessionVersion && s.LastUsedAt > used && s.CreatedAt > begun)).ToListAsync(ct);
        return new AccountWorkResponse(user.Id, user.Name, user.Email, user.IsDisabled, figures, sessions);
    }
}
