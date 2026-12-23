using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Versions.GetVersion;

[Requires(Permission.PrepareConfiguration, Permission.PublishConfiguration)]
public sealed record GetVersionQuery(int Number) : IQuery<VersionResponse>;

/// <param name="Changes">What this version changed when it was published.</param>
/// <param name="RollBackPreview">What going back to this version would change right now.</param>
/// <param name="RollBackProblems">Why going back is not possible, if it is not.</param>
public sealed record VersionResponse(
    int Number, int CurrentVersion, string Source, Guid? DraftId, int? RestoredVersion, DateTimeOffset PublishedAt, ActorResponse PublishedBy,
    IReadOnlyList<DifferenceResponse> Changes, IReadOnlyList<DifferenceResponse> RollBackPreview,
    IReadOnlyList<ConfigurationProblem> RollBackProblems);
