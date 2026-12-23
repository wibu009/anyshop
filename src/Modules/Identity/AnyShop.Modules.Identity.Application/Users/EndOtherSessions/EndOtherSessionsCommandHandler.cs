using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.EndOtherSessions;

internal sealed class EndOtherSessionsCommandHandler(
    IUserRepository users, IUserSession session, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentAccess currentAccess)
    : ICommandHandler<EndOtherSessionsCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EndOtherSessionsCommand command, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var user = (await users.FindAsync(access.Actor.Id, ct))!;
        user.EndSessions();
        audit.Record(AccountEvents.For(user, "sessions-ended", $"{user.Email} signed out everywhere else"));
        await unitOfWork.SaveChangesAsync(ct);
        await session.StartAsync(user, access.Confirmation);
        return user.Id;
    }
}
