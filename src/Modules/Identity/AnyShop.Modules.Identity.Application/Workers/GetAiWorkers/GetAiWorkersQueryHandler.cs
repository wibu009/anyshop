using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Domain.Workers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Workers.GetAiWorkers;

internal sealed class GetAiWorkersQueryHandler(IReadDb db, TimeProvider clock) : IQueryHandler<GetAiWorkersQuery, AiWorkersResponse>
{
    public async Task<Result<AiWorkersResponse>> HandleAsync(GetAiWorkersQuery query, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var workers = await db.Query<AiWorker>().OrderByDescending(w => w.CreatedAt).Take(200)
            .Join(db.Query<User>(), w => w.ResponsibleUserId, u => u.Id, (w, u) => new { Worker = w, u.Email }).ToListAsync(ct);
        return new AiWorkersResponse(AiJobs.All, workers.ConvertAll(x => new AiWorkerResponse(x.Worker.Id, x.Worker.Name, x.Worker.Job, x.Email,
            x.Worker.KeyExpiresAt, x.Worker.LastWorkedAt, x.Worker.LockedAt, x.Worker.LockReason, x.Worker.ClosedAt, x.Worker.Limits,
            now - x.Worker.HourStartedAt < TimeSpan.FromHours(1) ? x.Worker.RequestsThisHour : 0,
            now - x.Worker.DayStartedAt < TimeSpan.FromDays(1) ? x.Worker.ReadToday : 0,
            now - x.Worker.DayStartedAt < TimeSpan.FromDays(1) ? x.Worker.ChangedToday : 0)));
    }
}
