namespace AnyShop.Common.Application.Access;

/// <summary>Whether the owner has stopped the shop, because somebody may have broken in.</summary>
public interface IEmergency
{
    /// <summary>Asks the database, so it counts at once and on every server.</summary>
    Task<bool> IsStoppedAsync(CancellationToken ct);

    /// <summary>
    /// The last answer that this server knows, a few seconds old at most. For work in the background, which can wait. A server that
    /// has just started says yes until it has looked.
    /// </summary>
    bool WasStopped { get; }
}
