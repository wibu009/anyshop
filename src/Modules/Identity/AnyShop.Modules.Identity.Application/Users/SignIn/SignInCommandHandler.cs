using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Authenticators;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

internal sealed class SignInCommandHandler(
    PasswordCheck check, SecondStep secondStep, SessionDesk sessions, SecurityMessages messages, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<SignInCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SignInCommand command, CancellationToken ct)
    {
        var passed = await check.CheckAsync(command.Email, command.Password, command.Code, ct);
        if (!passed.IsSuccess)
        {
            return passed.Error;
        }

        // The password of a sample account is public anyway, so an agent may also use it alone.
        var (user, code) = passed.Value;
        if (code == CodeAnswer.NotSetUp && !user.IsSample && await secondStep.HasPasskeyAsync(user.Id, ct))
        {
            return UserErrors.PasskeyNeeded;
        }

        var how = code switch
        {
            CodeAnswer.Right => "with the password and a code",
            CodeAnswer.Recovery => "with the password and a recovery code",
            _ => "with the password",
        };
        audit.Record(AccountEvents.By(user, "signed-in", $"{user.Email} signed in {how}"));
        if (code == CodeAnswer.Recovery)
        {
            await messages.TellAsync(user, "A recovery code was used",
                $"Someone signed in as {user.Email} with a recovery code, which works only once. If this was not you, choose a new password "
                + "and set up the authenticator app again. That also makes new recovery codes.", ct);
        }

        // The code was as good as asking again. With a passkey, only the passkey counts for that.
        await sessions.StartAsync(user, how, code == CodeAnswer.NotSetUp ? null : new Confirmation(clock.GetUtcNow(), WithPasskey: false), ct);
        return user.Id;
    }
}
