using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Versions.GetVersions;

/// <param name="Before">The last version of the previous page; the next page continues after it.</param>
[Requires(Permission.PrepareConfiguration, Permission.PublishConfiguration)]
public sealed record GetVersionsQuery(int? Before) : IQuery<IReadOnlyList<VersionSummaryResponse>>;

public sealed record VersionSummaryResponse(
    int Number, string Source, Guid? DraftId, int? RestoredVersion, DateTimeOffset PublishedAt, ActorResponse PublishedBy);
