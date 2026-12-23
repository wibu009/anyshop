using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

internal sealed class SignInCommandHandler(PasswordCheck check, IReadDb db, IUserSession session, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<SignInCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SignInCommand command, CancellationToken ct)
    {
        var checkedUser = await check.CheckAsync(command.Email, command.Password, ct);
        if (!checkedUser.IsSuccess)
        {
            return checkedUser.Error;
        }

        // The password of a sample account is public anyway, so an agent may also use it alone.
        var user = checkedUser.Value;
        if (!user.IsSample && await db.Query<Passkey>().AnyAsync(p => p.UserId == user.Id, ct))
        {
            return UserErrors.PasskeyNeeded;
        }

        audit.Record(AccountEvents.By(user, "signed-in", $"{user.Email} signed in with the password"));
        await unitOfWork.SaveChangesAsync(ct);
        await session.StartAsync(user, confirmation: null);
        return user.Id;
    }
}
