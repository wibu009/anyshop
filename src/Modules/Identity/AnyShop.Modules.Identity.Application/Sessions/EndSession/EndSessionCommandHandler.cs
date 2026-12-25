using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Sessions;

namespace AnyShop.Modules.Identity.Application.Sessions.EndSession;

internal sealed class EndSessionCommandHandler(OwnAccount account, ISessionRepository sessions, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<EndSessionCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EndSessionCommand command, CancellationToken ct)
    {
        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        if (await sessions.FindAsync(command.Id, ct) is not { EndedAt: null } session || session.UserId != locked.Value.Id)
        {
            return SessionErrors.NotFound;
        }

        session.End(clock.GetUtcNow());
        audit.Record(AccountEvents.For(locked.Value, "session-ended", $"{locked.Value.Email} signed out on {session.Device}"));
        return session.Id;
    }
}
