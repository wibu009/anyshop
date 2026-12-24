namespace AnyShop.Common.Application.Outbox;

public interface IOutboxProcessor
{
    /// <summary>Does the next piece of work that is due.</summary>
    /// <returns>False if there was nothing to do.</returns>
    Task<bool> ProcessNextAsync(CancellationToken ct);
}
