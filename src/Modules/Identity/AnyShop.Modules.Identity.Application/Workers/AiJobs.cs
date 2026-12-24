using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Domain.Workers;

namespace AnyShop.Modules.Identity.Application.Workers;

/// <param name="Limits">What fits a normal shop. The owner can change it for a worker.</param>
public sealed record AiJobInfo(AiJob Job, string Name, string Description, WorkLimits Limits);

/// <summary>What there is to do for an AI worker.</summary>
public static class AiJobs
{
    public static readonly IReadOnlyList<AiJobInfo> All =
    [
        new(AiJob.Reorder, "Suggest what to reorder",
            "It sees products, their stock and how much was sold, and suggests quantities. A person decides. It sees no customers, orders, prices or costs.",
            new WorkLimits(RequestsPerHour: 120, ReadPerDay: 20_000, ChangedPerDay: 1_000)),
    ];
}
