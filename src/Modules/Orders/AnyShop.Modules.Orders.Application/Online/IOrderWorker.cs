namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>What has to happen without a request. The host calls it regularly.</summary>
public interface IOrderWorker
{
    /// <summary>Cancels orders whose payment did not come in time and releases their goods (rule 5.4).</summary>
    Task ExpireOrdersAsync(CancellationToken ct);
}
