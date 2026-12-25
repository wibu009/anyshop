using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>Writes messages about accounts and sensitive changes. The worker sends them after the transaction.</summary>
internal sealed class SecurityMessages(ISecurityRepository security, IUserRepository users, TimeProvider clock) : IOwnerMessages
{
    Task IOwnerMessages.TellAsync(string subject, string body, CancellationToken ct) => TellOwnerAsync(subject, body, ct);

    /// <summary>The address that receives them now. A change of the address is reported to the old one.</summary>
    public async Task<string?> GetAddressAsync(CancellationToken ct) =>
        (await security.GetAsync(ct)).NotificationEmail ?? (await users.FindOwnerAsync(ct))?.Email;

    /// <summary>Tells the person whose account it is. The owner gets it where all security messages go.</summary>
    public async Task TellAsync(User user, string subject, string body, CancellationToken ct)
    {
        if (user.IsOwner)
        {
            await TellOwnerAsync(subject, body, ct);
        }
        else
        {
            security.Add(Notification.Create(user.Email, subject, body, pendingChangeId: null, clock.GetUtcNow()));
        }
    }

    /// <param name="change">The message then contains a link to cancel it.</param>
    public async Task TellOwnerAsync(string subject, string body, CancellationToken ct, PendingChange? change = null)
    {
        if (await GetAddressAsync(ct) is { } address)
        {
            security.Add(Notification.Create(address, subject, body, change?.Id, clock.GetUtcNow()));
        }
    }
}
