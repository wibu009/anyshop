namespace AnyShop.Modules.Identity.Domain.Workers;

/// <summary>How much an AI worker may do. Enough for its job, and too little to copy the whole shop.</summary>
public sealed record WorkLimits(int RequestsPerHour, int ReadPerDay, int ChangedPerDay)
{
    public const int Most = 1_000_000;
}
