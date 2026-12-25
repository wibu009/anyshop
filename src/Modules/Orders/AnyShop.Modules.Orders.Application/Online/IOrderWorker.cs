namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>What has to happen without a request. The host calls it regularly.</summary>
public interface IOrderWorker
{
    /// <summary>Orders whose time is over.</summary>
    Task<IReadOnlyList<Guid>> GetExpiredAsync(CancellationToken ct);

    /// <summary>Cancels an order whose payment did not come in time and releases its goods (rule 5.4).</summary>
    /// <remarks>Use a new scope for every order, so one that fails does not stop the others.</remarks>
    Task ExpireAsync(Guid orderId, CancellationToken ct);

    /// <summary>Deletes old positions of people who deliver, whose phones lost the connection (rule 5.15).</summary>
    Task ForgetPositionsAsync(CancellationToken ct);

    /// <summary>Deletes what guests asked for at a table some hours ago (rule 5.24).</summary>
    Task ForgetGuestRequestsAsync(CancellationToken ct);
}
