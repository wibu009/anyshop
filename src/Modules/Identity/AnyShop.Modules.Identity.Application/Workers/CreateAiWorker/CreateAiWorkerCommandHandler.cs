using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Workers;

namespace AnyShop.Modules.Identity.Application.Workers.CreateAiWorker;

internal sealed class CreateAiWorkerCommandHandler(
    IAiWorkerRepository workers, SecurityMessages messages, IAuditLog audit, IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<CreateAiWorkerCommand, NewWorkerKeyResponse>
{
    public async Task<Result<NewWorkerKeyResponse>> HandleAsync(CreateAiWorkerCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var name = checks.Text(command.Name, "name", "Name", 100);
        var job = AiJobs.All.SingleOrDefault(j => j.Job == command.Job);
        checks.That(job is not null, "job", "Choose what the worker does.");
        var limits = WorkerInput.Check(checks, command.DaysValid, command.Limits, job?.Limits);
        if (checks.Error is { } error)
        {
            return error;
        }

        var key = AssistantKeys.Generate();
        var worker = AiWorker.Create(name, job!.Job, limits!, currentActor.Get(), AssistantKeys.Hash(key), command.DaysValid!.Value, clock.GetUtcNow());
        workers.Add(worker);
        audit.Record(new AuditEvent("ai-worker.created", "AI worker", worker.Id.ToString(), $"Created the AI worker \"{name}\": {job.Name}")
        {
            After = new { worker.KeyExpiresAt, worker.Limits },
        });
        await messages.TellOwnerAsync("A new AI worker",
            $"The AI worker \"{name}\" got a key for your shop. Its only job: {job.Name}. If you did not do this, close it on the page \"AI workers\", "
            + "and sign out everywhere else on the page \"My account\".", ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new NewWorkerKeyResponse(worker.Id, name, worker.KeyExpiresAt, key);
    }
}

internal sealed class RestartAiWorkerCommandHandler(
    IAiWorkerRepository workers, SecurityMessages messages, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RestartAiWorkerCommand, NewWorkerKeyResponse>
{
    public async Task<Result<NewWorkerKeyResponse>> HandleAsync(RestartAiWorkerCommand command, CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<NewWorkerKeyResponse>($"worker:{command.Id}", async () =>
        {
            if (await workers.FindAsync(command.Id, ct) is not { } worker)
            {
                return AiWorkerErrors.NotFound;
            }

            if (worker.ClosedAt is not null)
            {
                return AiWorkerErrors.Closed;
            }

            if (worker.IsBuiltIn)
            {
                return AiWorkerErrors.BuiltIn;
            }

            var checks = new InputChecks();
            var limits = WorkerInput.Check(checks, command.DaysValid, command.Limits, worker.Limits);
            if (checks.Error is { } error)
            {
                return error;
            }

            var key = AssistantKeys.Generate();
            var reason = worker.LockReason;
            worker.Restart(AssistantKeys.Hash(key), command.DaysValid!.Value, limits!, clock.GetUtcNow());
            audit.Record(new AuditEvent("ai-worker.restarted", "AI worker", worker.Id.ToString(),
                $"Gave the AI worker \"{worker.Name}\" a new key{(reason is null ? "" : $", after it was locked: {reason}")}")
            {
                After = new { worker.KeyExpiresAt, worker.Limits },
            });
            await messages.TellOwnerAsync("A new key for an AI worker",
                $"The AI worker \"{worker.Name}\" got a new key for your shop. It may send {limits!.RequestsPerHour} requests in an hour, and read {limits.ReadPerDay} and change "
                + $"{limits.ChangedPerDay} records in a day. If you did not do this, close it on the page \"AI workers\", and sign out everywhere else on the page \"My account\".", ct);
            return new NewWorkerKeyResponse(worker.Id, worker.Name, worker.KeyExpiresAt, key);
        }, ct);
}

internal static class WorkerInput
{
    public static WorkLimits? Check(InputChecks checks, int? daysValid, LimitsInput? input, WorkLimits? normal)
    {
        var limits = input is null ? normal : new WorkLimits(input.RequestsPerHour, input.ReadPerDay, input.ChangedPerDay);
        checks.That(daysValid is >= 1 and <= AiWorker.MaxDaysValid, "daysValid", $"A key can be valid for 1 to {AiWorker.MaxDaysValid} days.");
        checks.That(limits is null || new[] { limits.RequestsPerHour, limits.ReadPerDay, limits.ChangedPerDay }.All(l => l is >= 1 and <= WorkLimits.Most),
            "limits", $"Every limit is a number from 1 to {WorkLimits.Most}.");
        return limits;
    }
}
