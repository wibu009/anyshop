namespace AnyShop.Modules.Identity.Domain.Sessions;

public interface ISessionRepository
{
    Task<Session?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>False also for the first sign-in of an account, because then every device is new.</summary>
    Task<bool> IsNewDeviceAsync(Guid userId, string deviceHash, CancellationToken ct);

    void Add(Session session);

    /// <summary>Writes down that the session is in use. Saved at once.</summary>
    Task TouchAsync(Guid id, string? address, DateTimeOffset now, CancellationToken ct);

    /// <summary>Deletes sessions that nobody used since then. Saved at once.</summary>
    Task ForgetAsync(DateTimeOffset before, CancellationToken ct);
}
