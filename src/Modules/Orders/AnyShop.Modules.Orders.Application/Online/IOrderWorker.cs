namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>What has to happen without a request. The host calls it regularly.</summary>
public interface IOrderWorker
{
    /// <summary>Cancels orders whose payment did not come in time and releases their goods (rule 5.4).</summary>
    /// <summary>Orders whose time is over.</summary>
    Task<IReadOnlyList<Guid>> GetExpiredAsync(CancellationToken ct);

    /// <summary>Use a new scope for every order, so one that fails does not stop the others.</summary>
    Task ExpireAsync(Guid orderId, CancellationToken ct);
}
