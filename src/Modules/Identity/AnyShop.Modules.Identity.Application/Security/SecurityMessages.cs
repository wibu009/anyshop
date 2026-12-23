using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>Writes messages for the owner. The worker sends them after the transaction.</summary>
internal sealed class SecurityMessages(ISecurityRepository security, IUserRepository users, TimeProvider clock)
{
    /// <summary>The address that receives them now. A change of the address is reported to the old one.</summary>
    public async Task<string?> GetAddressAsync(CancellationToken ct) =>
        (await security.GetAsync(ct)).NotificationEmail ?? (await users.FindOwnerAsync(ct))?.Email;

    /// <param name="change">The message then contains a link to cancel it.</param>
    public async Task TellOwnerAsync(string subject, string body, CancellationToken ct, PendingChange? change = null)
    {
        if (await GetAddressAsync(ct) is { } address)
        {
            security.Add(Notification.Create(address, subject, body, change?.Id, clock.GetUtcNow()));
        }
    }
}
