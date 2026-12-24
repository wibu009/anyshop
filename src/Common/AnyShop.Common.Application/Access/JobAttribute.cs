using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>
/// Only an AI worker with this job. People and other workers are refused, also the owner. What it reads and changes is
/// counted, so the request or its answer must say how much that is.
/// </summary>
public sealed class JobAttribute(AiJob job) : AccessAttribute
{
    public AiJob Job => job;

    public override Error? Check(Access access) => access.Job == job ? null : AccessErrors.NotAllowed;
}

/// <summary>An answer to an AI worker, or a command of one.</summary>
public interface ICounted
{
    /// <summary>How many records it contains.</summary>
    int Records { get; }
}
