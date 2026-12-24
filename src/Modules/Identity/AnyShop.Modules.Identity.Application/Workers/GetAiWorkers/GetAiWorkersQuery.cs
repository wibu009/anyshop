using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Domain.Workers;

namespace AnyShop.Modules.Identity.Application.Workers.GetAiWorkers;

[OwnerOnly]
public sealed record GetAiWorkersQuery : IQuery<AiWorkersResponse>;

public sealed record AiWorkersResponse(IReadOnlyList<AiJobInfo> Jobs, IReadOnlyList<AiWorkerResponse> Workers);

/// <param name="LockReason">Which limit it went over, if it is locked.</param>
public sealed record AiWorkerResponse(
    Guid Id, string Name, AiJob Job, string Responsible, DateTimeOffset KeyExpiresAt, DateTimeOffset? LastWorkedAt, DateTimeOffset? LockedAt,
    string? LockReason, DateTimeOffset? ClosedAt, WorkLimits Limits, int RequestsThisHour, int ReadToday, int ChangedToday, bool IsBuiltIn);
