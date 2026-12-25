namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>What has to happen without a request. The host calls it every few seconds.</summary>
public interface ISecurityWorker
{
    /// <summary>Puts changes into effect whose time has come. None while the shop is stopped.</summary>
    Task ApplyDueChangesAsync(CancellationToken ct);

    /// <summary>Tells the owner about accounts that gave away much more than usual.</summary>
    Task LookForUnusualAsync(CancellationToken ct);

    /// <summary>Nobody needs to know for longer which devices signed in.</summary>
    Task ForgetOldSessionsAsync(CancellationToken ct);

    /// <summary>Sends new entries of the audit log to the storage outside, if the server has one.</summary>
    /// <returns>False if there is nothing more to send now.</returns>
    Task<bool> CopyAuditLogAsync(CancellationToken ct);

    /// <returns>False if there was nothing to send.</returns>
    Task<bool> SendNextMessageAsync(CancellationToken ct);
}
