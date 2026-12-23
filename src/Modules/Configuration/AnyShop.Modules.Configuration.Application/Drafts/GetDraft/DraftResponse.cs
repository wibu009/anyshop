using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Identity.Contracts;

using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDraft;

public sealed record ChangeResponse(string Section, string Key, JsonObject? Value);

public sealed record ApprovalResponse(ActorResponse By, DateTimeOffset At);

/// <param name="IsOutdated">Another version was published after the draft was made.</param>
/// <param name="Preview">What publishing would change right now. Empty once the draft is closed.</param>
/// <param name="Problems">What has to be fixed before the draft can be approved.</param>
public sealed record DraftResponse(
    Guid Id, string Title, string Status, int Revision, int BaseVersion, int CurrentVersion, bool IsOutdated,
    IReadOnlyList<ChangeResponse> Changes, IReadOnlyList<DifferenceResponse> Preview, IReadOnlyList<ConfigurationProblem> Problems,
    ApprovalResponse? Approval, int? PublishedVersion, ActorResponse CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
