using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain.Drafts;

namespace AnyShop.Modules.Configuration.Domain;

public static class ConfigurationErrors
{
    public static readonly Error PeopleOnly = Error.Forbidden(
        "Only a person can approve, publish or roll back the configuration. An AI can prepare a draft.");

    public static readonly Error DraftNotFound = Error.NotFound("This draft does not exist.");

    public static readonly Error VersionNotFound = Error.NotFound("This version does not exist.");

    public static readonly Error Edited = Error.Conflict(
        "draft_edited", "The draft was edited after you opened it. Reload it and look at the new content first.");

    public static readonly Error NotApproved = Error.Conflict(
        "not_approved", "This version of the draft is not approved. Any edit after an approval needs a new one.");

    public static readonly Error Outdated = Error.Conflict(
        "draft_outdated", "Another configuration was published after this draft was made. Update the draft and check it again.");

    public static readonly Error NothingToPublish = Error.Conflict(
        "nothing_to_publish", "This draft changes nothing.");

    public static readonly Error VersionChanged = Error.Conflict(
        "version_changed", "Another configuration was published in the meantime. Reload the page and check again.");

    public static readonly Error NothingToRollBack = Error.Conflict(
        "nothing_to_roll_back", "That version has the same content as the published one.");

    public static Error TooManyDrafts(int max) => Error.Conflict(
        "too_many_drafts", $"You already have {max} open drafts. Update one of them, or ask the owner to publish or discard some.");

    public static Error Closed(DraftStatus status) => Error.Conflict(
        "draft_closed", $"This draft is already {(status == DraftStatus.Published ? "published" : "discarded")}.");

    public static Error Invalid(IEnumerable<string> problems) => Error.Conflict(
        "configuration_invalid", $"This configuration cannot be published. {string.Join(" ", problems)}");
}
