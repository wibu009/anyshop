using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Application.Workers;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Workers;
using AnyShop.Modules.Identity.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity.Infrastructure.Workers;

internal sealed class BuiltInWorkers(AnyShopDbContext db, ICurrentActor currentActor, IHttpContextAccessor accessor, TimeProvider clock, IEmergency emergency) : IBuiltInWorkers
{
    public Task<Guid> HireAsync(AiJob job, string name, int timesPerDay, CancellationToken ct)
    {
        // The key is forgotten at once, so nobody can come in with it.
        var worker = AiWorker.CreateBuiltIn(name, job, LimitsFor(AiJobs.All.Single(j => j.Job == job).Limits, timesPerDay), currentActor.Get(), AssistantKeys.Hash(AssistantKeys.Generate()), clock.GetUtcNow());
        db.Add(worker);
        return Task.FromResult(worker.Id);
    }

    /// <summary>More than the longest work needs, all of it in one hour.</summary>
    private static WorkLimits LimitsFor(WorkLimits normal, int times) => new(
        Math.Max(normal.RequestsPerHour, times * 50), Math.Max(normal.ReadPerDay, times * 4_000), Math.Max(normal.ChangedPerDay, times * 1_000));

    public async Task<string?> FindProblemAsync(Guid workerId, CancellationToken ct)
    {
        if (await emergency.IsStoppedAsync(ct))
        {
            return "The owner has stopped the shop, so no AI works now.";
        }

        var worker = await db.Set<AiWorker>().AsNoTracking().SingleOrDefaultAsync(w => w.Id == workerId, ct);
        return worker is null || worker.ClosedAt is not null ? "Somebody closed it on the page \"AI\"."
            : worker.LockReason is { } reason ? $"It is locked, because it went over a limit: {reason}." : null;
    }

    public Task<bool> IsLockedAsync(Guid workerId, CancellationToken ct) => db.Set<AiWorker>().AnyAsync(w => w.Id == workerId && w.LockReason != null && w.ClosedAt == null, ct);

    public async Task CloseAsync(Guid workerId, CancellationToken ct) =>
        (await db.Set<AiWorker>().SingleOrDefaultAsync(w => w.Id == workerId && w.IsBuiltIn, ct))?.Close(clock.GetUtcNow());

    public async Task<bool> RunAsync(Guid workerId, IServiceProvider scope, Func<Task> work, CancellationToken ct)
    {
        if (await emergency.IsStoppedAsync(ct))
        {
            return false;
        }

        var hash = await db.Set<AiWorker>().AsNoTracking().Where(w => w.Id == workerId && w.IsBuiltIn).Select(w => w.KeyHash).SingleOrDefaultAsync(ct);
        if (hash is null || await scope.GetRequiredService<IWorkerGate>().EnterAsync(workerId, hash, ct) is not { } worker)
        {
            return false;
        }

        // Everything that asks who is there looks at the request, so this work gets one of its own.
        var context = new DefaultHttpContext { RequestServices = scope, User = SessionClaims.For(worker.ToActor(), "built-in") };
        context.Features.Set(new Access(worker.ToActor(), IsOwner: false, new HashSet<Permission>(), LocationIds: null, MaxDiscountPercent: 0, MaxRefund: 0,
            HasPasskey: false, Confirmation: null, Job: worker.Job));
        accessor.HttpContext = context;
        try
        {
            await work();
        }
        finally
        {
            accessor.HttpContext = null;
        }

        return true;
    }
}
