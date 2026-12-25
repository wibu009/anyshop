using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Security.StopShop;

internal sealed class StopShopCommandHandler(
    ISecurityRepository security, IUserRepository users, OwnAccount account, SessionDesk sessions, SecurityMessages messages, ICurrentAccess access,
    EmergencyMemory memory, IAuditLog audit, TimeProvider clock) : ICommandHandler<StopShopCommand, DateTimeOffset>
{
    public async Task<Result<DateTimeOffset>> HandleAsync(StopShopCommand command, CancellationToken ct)
    {
        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        // Also if the shop is stopped already: whoever signed in since has to leave again.
        var shop = await security.GetAsync(ct);
        shop.Stop(clock.GetUtcNow());
        // Work in the background of this server waits from now on. Other servers look every few seconds.
        memory.WasStopped = true;
        await users.EndSessionsExceptAsync(locked.Value.Id, ct);
        locked.Value.EndSessions();
        audit.Record(new AuditEvent("security.stopped", "Security", "shop", "Stopped refunds, prices and settings, and signed everybody out"));
        await messages.TellOwnerAsync("The shop was stopped",
            "Refunds, prices, settings and new accounts wait, no AI gets in, and everybody was signed out. Selling goes on. "
            + "The page \"Security\" says what to do next and starts everything again.", ct);
        await sessions.ContinueAsync(locked.Value, access.Get().Confirmation, ct);
        return shop.StoppedAt!.Value;
    }
}

internal sealed class ResumeShopCommandHandler(ISecurityRepository security, SecurityMessages messages, IAuditLog audit, TimeProvider clock) : ICommandHandler<ResumeShopCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(ResumeShopCommand command, CancellationToken ct)
    {
        var shop = await security.GetAsync(ct);
        if (shop.StoppedAt is null)
        {
            return true;
        }

        shop.Resume();
        foreach (var change in await security.GetWaitingAsync(ct))
        {
            change.WaitAgain(clock.GetUtcNow());
        }

        audit.Record(new AuditEvent("security.resumed", "Security", "shop", "Started refunds, prices and settings again"));
        await messages.TellOwnerAsync("The shop goes on",
            "Refunds, prices and settings work again. Changes that are still waiting take effect in 24 hours at the earliest. If this was not you, stop the shop again and choose a new password.", ct);
        return true;
    }
}
