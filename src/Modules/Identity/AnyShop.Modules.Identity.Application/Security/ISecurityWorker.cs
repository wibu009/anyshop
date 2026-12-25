namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>What has to happen without a request. The host calls it every few seconds.</summary>
public interface ISecurityWorker
{
    /// <summary>Puts changes into effect whose time has come.</summary>
    Task ApplyDueChangesAsync(CancellationToken ct);

    /// <summary>Nobody needs to know for longer which devices signed in.</summary>
    Task ForgetOldSessionsAsync(CancellationToken ct);

    /// <returns>False if there was nothing to send.</returns>
    Task<bool> SendNextMessageAsync(CancellationToken ct);
}
