using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>
/// Counts what the current AI worker does. A worker that goes over a limit is locked at once, and the owner hears about
/// it: the key may be stolen, or the worker may have lost its way (docs/SECURITY.md).
/// </summary>
public interface IWorkMeter
{
    /// <summary>Must run outside a transaction, because the lock has to stay even if the work is refused.</summary>
    Task<Result> UseAsync(int read, int changed, CancellationToken ct);
}
