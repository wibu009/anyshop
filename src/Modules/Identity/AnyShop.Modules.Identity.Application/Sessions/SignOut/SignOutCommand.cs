using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Application.Sessions.SignOut;

/// <summary>Also for somebody whose session has ended already. A copy of the cookie does not work afterwards either.</summary>
[Public]
public sealed record SignOutCommand : ICommand<bool>;

internal sealed class SignOutCommandHandler(SessionDesk sessions) : ICommandHandler<SignOutCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(SignOutCommand command, CancellationToken ct)
    {
        await sessions.EndAsync(ct);
        return true;
    }
}
