namespace AnyShop.Modules.Identity.Domain.Security;

public interface INotificationQueue
{
    /// <summary>The next message to send, locked until the transaction ends. Skips what another worker has.</summary>
    Task<Notification?> LockNextAsync(DateTimeOffset now, CancellationToken ct);
}
