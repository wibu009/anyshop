using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.StartConfirmation;

internal sealed class StartConfirmationCommandHandler(IPasskeys passkeys, IUserRepository users, ICurrentAccess access)
    : ICommandHandler<StartConfirmationCommand, PasskeyChallenge>
{
    public async Task<Result<PasskeyChallenge>> HandleAsync(StartConfirmationCommand command, CancellationToken ct) =>
        await passkeys.StartProvingAsync(await users.FindAsync(access.Get().Actor.Id, ct));
}
