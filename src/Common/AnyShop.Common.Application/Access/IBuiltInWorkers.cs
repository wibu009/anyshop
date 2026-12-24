using AnyShop.Common.Domain;

namespace AnyShop.Common.Application.Access;

/// <summary>AI workers that run inside the server, with an account of their own like all others.</summary>
public interface IBuiltInWorkers
{
    /// <summary>Closes the old one for this job and makes a new one with fresh counters. The caller saves the change.</summary>
    /// <param name="timesPerDay">How often it may do its job. Its other limits follow from that, so normal work never locks it.</param>
    Task<Guid> HireAsync(AiJob job, string name, int timesPerDay, CancellationToken ct);

    /// <returns>Why it cannot work, for the owner. Null if it can.</returns>
    Task<string?> FindProblemAsync(Guid workerId, CancellationToken ct);

    /// <summary>The caller saves the change.</summary>
    Task CloseAsync(AiJob job, CancellationToken ct);

    /// <summary>Does some work as this worker. Counts it as one request. Use a new scope for every piece of work.</summary>
    /// <returns>False if the worker is locked or closed. Then nothing happened.</returns>
    Task<bool> RunAsync(Guid workerId, IServiceProvider scope, Func<Task> work, CancellationToken ct);
}
