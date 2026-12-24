using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Domain.Workers;

/// <summary>
/// An AI that does one job by itself. A person is responsible for it. Its key is valid for a short time, and its limits
/// hold even if the key is right, because a thief with the key looks the same.
/// </summary>
public sealed class AiWorker
{
    public const int MaxDaysValid = 14;

    /// <summary>Shorter than a day, so work that starts every night at about the same time never counts twice.</summary>
    private static readonly TimeSpan Day = TimeSpan.FromHours(20);

    private AiWorker()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>It works inside the server, so nobody has its key. It is counted and locked like every other worker.</summary>
    public bool IsBuiltIn { get; private set; }
    public AiJob Job { get; private set; }
    public Guid ResponsibleUserId { get; private set; }

    /// <summary>The key itself is shown once and never stored.</summary>
    public string KeyHash { get; private set; } = null!;
    public DateTimeOffset KeyExpiresAt { get; private set; }
    public WorkLimits Limits { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastWorkedAt { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    /// <summary>Which limit it went over.</summary>
    public string? LockReason { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset HourStartedAt { get; private set; }
    public int RequestsThisHour { get; private set; }
    public DateTimeOffset DayStartedAt { get; private set; }
    public int ReadToday { get; private set; }
    public int ChangedToday { get; private set; }

    public static AiWorker Create(string name, AiJob job, WorkLimits limits, Actor creator, string keyHash, int daysValid, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), Name = name, Job = job, Limits = limits, ResponsibleUserId = creator.Id, KeyHash = keyHash,
            KeyExpiresAt = now.AddDays(daysValid), CreatedAt = now, HourStartedAt = now, DayStartedAt = now,
        };

    /// <param name="keyHash">Of a key that nobody ever saw.</param>
    public static AiWorker CreateBuiltIn(string name, AiJob job, WorkLimits limits, Actor creator, string keyHash, DateTimeOffset now)
    {
        var worker = Create(name, job, limits, creator, keyHash, daysValid: 0, now);
        (worker.IsBuiltIn, worker.KeyExpiresAt) = (true, now.AddYears(100));
        return worker;
    }

    public int RequestsInHourOf(DateTimeOffset now) => now - HourStartedAt < TimeSpan.FromHours(1) ? RequestsThisHour : 0;

    public (int Read, int Changed) WorkInDayOf(DateTimeOffset now) => now - DayStartedAt < Day ? (ReadToday, ChangedToday) : (0, 0);

    public bool CanWork(DateTimeOffset now) => ClosedAt is null && LockedAt is null && now < KeyExpiresAt;

    /// <summary>Counts what it does now.</summary>
    /// <returns>False if that is too much. The worker is locked then.</returns>
    public bool TryUse(int requests, int read, int changed, DateTimeOffset now)
    {
        if (now - HourStartedAt >= TimeSpan.FromHours(1))
        {
            (HourStartedAt, RequestsThisHour) = (now, 0);
        }

        if (now - DayStartedAt >= Day)
        {
            (DayStartedAt, ReadToday, ChangedToday) = (now, 0, 0);
        }

        LastWorkedAt = now;
        RequestsThisHour += requests;
        ReadToday += read;
        ChangedToday += changed;
        var reason = RequestsThisHour > Limits.RequestsPerHour ? $"more than {Limits.RequestsPerHour} requests in an hour"
            : ReadToday > Limits.ReadPerDay ? $"more than {Limits.ReadPerDay} records read in a day"
            : ChangedToday > Limits.ChangedPerDay ? $"more than {Limits.ChangedPerDay} records changed in a day"
            : null;
        if (reason is null)
        {
            return true;
        }

        (LockedAt, LockReason) = (now, reason);
        return false;
    }

    /// <summary>A new key replaces the old one, and the worker starts with fresh counters. Nobody unlocks a worker and keeps its key.</summary>
    public void Restart(string keyHash, int daysValid, WorkLimits limits, DateTimeOffset now) =>
        (KeyHash, KeyExpiresAt, Limits, LockedAt, LockReason, HourStartedAt, RequestsThisHour, DayStartedAt, ReadToday, ChangedToday) =
        (keyHash, now.AddDays(daysValid), limits, null, null, now, 0, now, 0, 0);

    /// <summary>Takes effect with the next request.</summary>
    public void Close(DateTimeOffset now) => ClosedAt ??= now;

    public Actor ToActor() => new(ActorType.AiAgent, Id, ResponsibleUserId);
}
