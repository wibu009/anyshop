using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users;

/// <summary>
/// The account behind the current request, locked. Ending sessions elsewhere locks the same row, so a request that
/// was allowed a moment ago cannot get a new session after its old one ended.
/// </summary>
internal sealed class OwnAccount(IUserRepository users, ISessionRepository sessions, ICurrentAccess currentAccess)
{
    /// <summary>Must run inside a transaction.</summary>
    public async Task<Result<User>> LockAsync(CancellationToken ct)
    {
        var access = currentAccess.Get();
        return await users.LockAsync(access.Actor.Id, ct) is { IsDisabled: false } user && user.SessionVersion == access.SessionVersion
            && access.SessionId is { } session && await sessions.FindAsync(session, ct) is { EndedAt: null }
            ? user
            : UserErrors.SessionEnded;
    }
}
