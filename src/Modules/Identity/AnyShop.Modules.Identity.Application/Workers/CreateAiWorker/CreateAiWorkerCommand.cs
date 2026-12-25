using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Application.Workers.CreateAiWorker;

/// <param name="Limits">Empty for what is normal for the job.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record CreateAiWorkerCommand(string? Name, AiJob? Job, int? DaysValid, LimitsInput? Limits) : ICommand<NewWorkerKeyResponse>;

/// <summary>Gives a worker a new key, and with it a new start if it was locked. The old key stops working at once.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record RestartAiWorkerCommand(Guid Id, int? DaysValid, LimitsInput? Limits) : ICommand<NewWorkerKeyResponse>;

/// <param name="Key">Shown this one time. Only its hash is stored, so nobody can look it up again.</param>
public sealed record NewWorkerKeyResponse(Guid Id, string Name, DateTimeOffset KeyExpiresAt, string Key)
{
    public override string ToString() => $"{nameof(NewWorkerKeyResponse)} {Id}";
}

/// <summary>How much a worker may do. More locks it.</summary>
public sealed record LimitsInput(int RequestsPerHour, int ReadPerDay, int ChangedPerDay);
