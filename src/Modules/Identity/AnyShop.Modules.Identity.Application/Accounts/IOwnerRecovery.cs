namespace AnyShop.Modules.Identity.Application.Accounts;

/// <summary>For an owner who can no longer sign in. Only someone who can start programs on the server can use it.</summary>
public interface IOwnerRecovery
{
    /// <summary>
    /// Gives the owner's account the password from the local settings, removes its passkeys, ends its sessions and
    /// cancels every waiting security change.
    /// </summary>
    Task RecoverAsync(CancellationToken ct);
}
