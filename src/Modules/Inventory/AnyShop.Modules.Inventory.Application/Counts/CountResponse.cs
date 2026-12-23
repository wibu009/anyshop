using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Counts;

public sealed record CountLineResponse(
    Guid VariantId, decimal Expected, decimal? Counted, IReadOnlyList<string>? ExpectedSerials, IReadOnlyList<string>? CountedSerials,
    decimal? Difference);

public sealed record CountResponse(
    Guid Id, Guid LocationId, string Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, ActorResponse Actor,
    IReadOnlyList<CountLineResponse> Lines);
